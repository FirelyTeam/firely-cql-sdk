#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using Hl7.Cql.Runtime;
using Hl7.Fhir.Introspection;
using Hl7.Fhir.Model;

namespace Hl7.Cql.Fhir
{
    public class FhirTypeResolver : BaseTypeResolver
    {
        public static readonly FhirTypeResolver Default = new FhirTypeResolver(ModelInfo.ModelInspector);

        /// <nodoc />
        public FhirTypeResolver(ModelInspector inspector)
        {
            _inspector = inspector;

            AddTypesFromInspector();
            // Types the model has but the SDK has no class for
            adjust();
        }

        internal override bool IsListType(Type type)
        {
            if (type.GetCustomAttribute<FhirTypeAttribute>() != null)
                return false;

            return base.IsListType(type);
        }


        internal override IEnumerable<Assembly> ModelAssemblies => _inspector.ClassMappings.Select(cm => cm.NativeType.Assembly).Distinct();
        internal override IEnumerable<string> ModelNamespaces => new[] { "Hl7.Fhir.Model" };

        internal override IEnumerable<(string alias, string type)> Aliases => base.Aliases
            .Concat(new[]
            {
                ("Range", typeof(Hl7.Fhir.Model.Range).FullName!),
                ("Task", typeof(Hl7.Fhir.Model.Task).FullName!),
            });

        /// <summary>
        /// Returns the concrete property for the given property name.
        /// </summary>
        /// <returns>The property, or <c>null</c> if the type or property is unknown.</returns>
        protected override PropertyInfo? GetPropertyCore(Type type, string propertyName)
        {
            PropertyInfo? result = null;

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Code<>) && propertyName == "value")
            {
                // Note the DeclaredOnly here, which is important to get to the Code<T>.Value property,
                // not the inherited PrimitiveType.Value property.
                result = type.GetProperty("Value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            }
            else
            {
                var cm = _inspector.FindClassMapping(type);
                if (cm != null)
                {
                    if (propertyName == "value" && cm.PrimitiveValueProperty is { } valueProp)
                    {
                        result = valueProp.NativeProperty;
                    }
                    else
                    {
                        var propMapping = cm.FindMappedElementByName(propertyName);
                        if (propMapping is { NativeProperty: { } nativeProperty })
                            result = new FhirModelPropertyInfo(nativeProperty, propMapping);
                    }
                }
                else
                {
                    var @base = base.GetPropertyCore(type, propertyName);
                    result = @base;
                }
            }

            return result;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Only a datatype choice with an enumerated list of types qualifies. An element that may hold
        /// any data type (its mapping lists <see cref="DataType"/> itself) and a contained-resource
        /// choice are left unenumerated: their alternatives are the whole model.
        /// </remarks>
        internal override IReadOnlyList<Type>? GetChoiceTypes(PropertyInfo property) =>
            property is FhirModelPropertyInfo { Mapping: { Choice: ChoiceType.DatatypeChoice, FhirType: { Length: > 1 } types } }
            && !types.Contains(typeof(DataType))
                ? types
                : null;

        /// <inheritdoc/>
        internal override string? GetModelTypeCanonical(Type type) =>
            _inspector.FindClassMapping(type)?.Canonical;

        internal override PropertyInfo? GetPrimaryCodePath(string typeSpecifier)
        {
            // This is not used by the data source, but we'll implement it nonetheless.
            var specifiedType = ResolveType(typeSpecifier);
            if (specifiedType == null) return null;

            var codeInterfaceType = typeof(ICoded<>).MakeGenericType(specifiedType);
            var codeProperty = codeInterfaceType.GetProperty("Code", BindingFlags.Instance | BindingFlags.Public);

            return codeProperty;
        }

        /// <summary>
        /// Returns a boolean indicating if we should use the type instead of the property
        /// </summary>
        internal override bool ShouldUseSourceObject(Type type, string propertyName)
        {
            // only handling FhirDateTime to avoid string conversions which are expensive
            return type == typeof(FhirDateTime) && propertyName == "value";
        }

        /// <remarks>
        /// Memoized via <see cref="PatientTypeInfo"/> in <see cref="BaseTypeResolver"/>. Asking the inspector for its
        /// patient mapping searches its class mappings and allocates while doing so; neither the inspector nor its
        /// mappings change over the lifetime of this resolver.
        /// </remarks>
        internal override PatientTypeInfo CreatePatientTypeInfo() =>
            new PatientTypeInfo(
                resolveType: () => _inspector.PatientMapping?.NativeType,
                // Every FHIR patient type implements IPatient, so the birth date is an interface call rather than
                // anything resolved by reflection; the patient type argument is not needed.
                resolveBirthDateGetter: _ => BirthDateGetter);

        private static readonly Func<object, object?> BirthDateGetter =
            static patient => (patient as IPatient)?.BirthDate;

        private readonly ModelInspector _inspector;

        private void adjust()
        {
            // Profiles of Quantity, whose instances are Quantity POCOs. Specialized primitives such as
            // positiveInt resolve to their own classes: those are not subclasses of their base's class.
            Types["{http://hl7.org/fhir}SimpleQuantity"] = Types["{http://hl7.org/fhir}Quantity"];
            Types["{http://hl7.org/fhir}MoneyQuantity"] = Types["{http://hl7.org/fhir}Quantity"];

            // Elements the profile models (QICore, USCore) declare with a type of their own, named after
            // the element, whose instances are the data type's POCOs.
            Types["{http://hl7.org/fhir}Patient.Telecom"] = Types["{http://hl7.org/fhir}ContactPoint"];
            Types["{http://hl7.org/fhir}Patient.Address"] = Types["{http://hl7.org/fhir}Address"];
        }

        private void AddTypesFromInspector()
        {
            var classes = _inspector.ClassMappings.Select(cm => ($"{{http://hl7.org/fhir}}{cm.Name}", cm.NativeType));

            // Ignore the valuesets, we have to resolve via bindings for now.
            foreach (var (name, type) in classes)
            {
                Types.TryAdd(name, type);
            }

            var bindings = from cm in _inspector.ClassMappings
                           from pm in cm.PropertyMappings
                           orderby pm.BindingName
                           where pm.BindingName is not null
                           group pm by pm.BindingName into pmg
                           select new { Name = pmg.Key, Type = pmg.First().ImplementingType };

            foreach (var binding in bindings)
            {
                var bindingName = "{http://hl7.org/fhir}" +
                    binding.Name.Replace("-", "_");

                Types.TryAdd(bindingName, binding.Type);
            }
        }
    }
}