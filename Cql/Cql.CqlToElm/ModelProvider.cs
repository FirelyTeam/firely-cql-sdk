/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Model;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// Additional function built on top of the <see cref="IModelProvider"/> and <see cref="ModelInfo"/> classes.
    /// </summary>
    public static class ModelProvider
    {
        /// <summary>
        /// Returns the <see cref="ModelInfo"/> for a model, given the model's name and version.
        /// </summary>
        /// <exception cref="ArgumentException">There is no model with the given uri.</exception>
        public static Model.ModelInfo GetModelFromName(this IModelProvider provider, string name, string? version = null) =>
            provider.TryGetModelFromName(name, out var model, version) ?
                model!
                : throw new InvalidOperationException($"Model {name} {(version is not null ? $"version {version}" : "")} is not available.");

        /// <summary>
        /// Creates a new <see cref="Elm.TypeSpecifier"/> based on a <see cref="Model.TypeSpecifier"/>.
        /// </summary>
        public static Elm.TypeSpecifier ToElm(this Model.TypeSpecifier ts, IModelProvider provider)
        {
            return ts switch
            {
                Model.ChoiceTypeSpecifier cts => cts.ToElm(provider),
                Model.ParameterTypeSpecifier pts => pts.ToElm(),
                Model.TupleTypeSpecifier tts => tts.ToElm(provider),
                Model.IntervalTypeSpecifier its => its.ToElm(provider),
                Model.NamedTypeSpecifier nts => nts.ToElm(provider),
                Model.ListTypeSpecifier lts => lts.ToElm(provider),
                _ => throw new ArgumentException($"Unknown type specifier type {ts.GetType()}.", nameof(ts))
            };
        }

        /// <summary>
        /// Creates a new <see cref="Elm.ChoiceTypeSpecifier"/> based on a <see cref="Model.ChoiceTypeSpecifier"/>.
        /// </summary>
        public static Elm.ChoiceTypeSpecifier ToElm(this Model.ChoiceTypeSpecifier cts, IModelProvider provider)
        {
            return new()
            {
                choice = cts.choice.Select(c => c.ToElm(provider)).ToArray(),
            };
        }

        /// <summary>
        /// Creates a new <see cref="Elm.ParameterTypeSpecifier"/> based on a <see cref="Model.ParameterTypeSpecifier"/>.
        /// </summary>
        public static Elm.ParameterTypeSpecifier ToElm(this Model.ParameterTypeSpecifier pts)
        {
            return new()
            {
                parameterName = pts.parameterName,
            };
        }

        /// <summary>
        /// Creates a new <see cref="Elm.TupleElementDefinition"/> based on a <see cref="Model.TupleTypeSpecifierElement"/>.
        /// </summary>
        public static Elm.TupleElementDefinition ToElm(this Model.TupleTypeSpecifierElement ttse, IModelProvider provider)
        {
            return new TupleElementDefinition
            {
                name = ttse.name,
                elementType = ttse.elementType?.ToElm(provider),
            };
        }

        /// <summary>
        /// Creates a new <see cref="Elm.TupleTypeSpecifier"/> based on a <see cref="Model.TupleTypeSpecifier"/>.
        /// </summary>
        public static Elm.TupleTypeSpecifier ToElm(this Model.TupleTypeSpecifier tts, IModelProvider provider) =>
            new()
            {
                element = tts.element.OrderBy(e=>e.name).Select(e => e.ToElm(provider)).ToArray(),
            };


        /// <summary>
        /// Creates a new <see cref="Elm.IntervalTypeSpecifier"/> based on a <see cref="Model.IntervalTypeSpecifier"/>.
        /// </summary>
        public static Elm.IntervalTypeSpecifier ToElm(this Model.IntervalTypeSpecifier its, IModelProvider provider)
        {
            var pts = its.pointTypeSpecifier?.ToElm(provider);
            if (pts is null)
            {
                if (its.pointType is not null && provider.TryGetTypeSpecifierForQualifiedName(its.pointType, out var stuff))
                    pts = stuff;
                else throw new ArgumentException($"Could not resolve interval point type {its.pointType}", nameof(its));
            }
            return new()
            {
                pointType = pts!
            };
        }

        /// <summary>
        /// Creates a new <see cref="Elm.NamedTypeSpecifier"/> based on a <see cref="Model.NamedTypeSpecifier"/>.
        /// </summary>
        public static Elm.NamedTypeSpecifier ToElm(this Model.NamedTypeSpecifier nts, IModelProvider provider)
        {
            var model = provider.GetModelFromName(nts.@namespace);

            return new()
            {
                name = QualifiedName.MakeQualifiedTypeName(model.url, nts.name)
            };
        }


        /// <summary>
        /// Creates a new <see cref="Elm.ListTypeSpecifier"/> based on a <see cref="Model.ListTypeSpecifier"/>.
        /// </summary>
        public static Elm.ListTypeSpecifier ToElm(this Model.ListTypeSpecifier lts, IModelProvider provider)
        {
            var ets = lts.elementTypeSpecifier?.ToElm(provider);
            if (ets is null)
            {
                if (lts.elementType is not null && provider.TryGetTypeSpecifierForQualifiedName(lts.elementType, out var stuff))
                    ets = stuff;
                else throw new ArgumentException($"Could not resolve list element type {lts.elementType}", nameof(lts));
            }
            return new()
            {
                elementType = ets!
            };
        }

        /// <summary>
        /// Gets the <see cref="TypeInfo"/> named <paramref name="name"/> in <paramref name="model"/>.
        /// </summary>
        /// <param name="model">The model to interrogate.</param>
        /// <param name="name">The name of the type, optionally prefixed with the name of the model.</param>
        /// <param name="result">The <see cref="TypeInfo"/>, if found.</param>
        /// <returns><see langword="true"/> if the info was found.</returns>
        public static bool TryGetTypeInfoFor(this ModelInfo model, string name, out TypeInfo? result)
        {
            var nonDottedName = name.StartsWith(model.name + ".") ?
                name[(model.name.Length + 1)..] : name;

            var typeInfo = from ti in model.typeInfo ?? Enumerable.Empty<TypeInfo>()
                           let n = ti.GetNameFromTypeInfo()
                           where n == nonDottedName
                           select ti;

            result = typeInfo.FirstOrDefault();
            return result is not null;
        }

        /// <summary>
        /// Uses the provider to resolve a type specified by a model's uri and a typename.
        /// </summary>
        /// <param name="provider">The model provider to resolve the type with.</param>
        /// <param name="uri">The uri for the model where the type can be found.</param>
        /// <param name="typeName">The name of the type to resolve.</param>
        /// <param name="model">The model, if the <paramref name="uri"/> could be resolved, otherwise <c>null</c>.</param>
        /// <param name="typeInfo">The type info, if both the model and the type could be resolved, otherwise <c>null</c></param>
        /// <returns>True if the type was found, false otherwise. In the latter case, <paramref name="model"/> might still be set if the
        /// model was found, but not the type.</returns>
        internal static bool TryFindTypeInfoByName(this IModelProvider provider, string uri,
            string typeName, out TypeInfo? typeInfo, out ModelInfo? model)
        {
            if (provider.TryGetModelFromUri(uri, out model)
                && model.TryGetTypeInfoFor(typeName, out typeInfo))
                return true;
            else
            {
                typeInfo = null;
                return false;
            }
        }

        /// <summary>
        /// Looks up the <see cref="ModelInfo"/> and <see cref="TypeInfo"/> for the type specified by <paramref name="type"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">When the named type could not be resolved.</exception>
        internal static ModelType FindTypeInfoByNamedType(this IModelProvider provider, Elm.NamedTypeSpecifier type)
        {
            var (uri, typeName) = type;
            if (!provider.TryFindTypeInfoByName(uri, typeName, out var typeInfo, out var model))
                throw new InvalidOperationException($"Type '{typeName}' was not found in model {model?.name ?? uri}.");

            return new(model!, typeInfo!);
        }

        /// <summary>
        /// The context info <paramref name="model"/> declares for the context named <paramref name="name"/>, such as
        /// <c>Patient</c>, or <see langword="null"/> if it declares none.
        /// </summary>
        internal static ContextInfo? FindContextInfo(this ModelInfo model, string name) =>
            model.contextInfo?.FirstOrDefault(ci => ci.name == name);

        internal static TypeInfo? FindTypeInfo(this ModelInfo model, string name)
        {
            var qualified = $"{model.name}.{name}";
            var type = model.typeInfo?.SingleOrDefault(t =>
            {
                var tName = t.Name();
                return tName == name || tName == qualified;
            });
            return type;
        }

        /// <summary>
        /// The name of <paramref name="typeInfo"/>, a type of <paramref name="model"/>, qualified with the name of the
        /// model, such as <c>FHIR.Quantity</c>: the form in which a <c>baseType</c> names it, and in which the translator
        /// looks up its conversions. A model info gives the model in the <c>namespace</c> of the class
        /// (<c>namespace="FHIR" name="Quantity"</c>), or gives no namespace and names the class with the model prefix
        /// (<c>name="FHIR.Quantity"</c>) or without it (<c>name="Quantity"</c>). The name is the one
        /// <see cref="TypeInfoHelpers.GetNameFromTypeInfo(TypeInfo)"/> gives, as for every type the translator looks up,
        /// so a name without a namespace loses its first segment even when that is not the model:
        /// <c>name="OccupationalData.UsualOccupation"</c> qualifies as <c>FHIR.UsualOccupation</c>.
        /// </summary>
        internal static string QualifiedNameOf(this ModelInfo model, TypeInfo typeInfo) =>
            $"{model.name}.{typeInfo.GetNameFromTypeInfo()}";

        /// <summary>
        /// The types of <paramref name="model"/> whose <c>baseType</c> is <paramref name="baseType"/>, a class of the
        /// same model.
        /// </summary>
        internal static IEnumerable<TypeInfo> FindDerivedTypes(this ModelInfo model, ClassInfo baseType)
        {
            var qualified = model.QualifiedNameOf(baseType);
            return (model.typeInfo ?? []).Where(type => type.baseType == qualified);
        }

        internal static string? Name(this TypeInfo t) => t switch
        {
            ClassInfo ci => ci.name,
            SimpleTypeInfo sti => sti.name,
            _ => null
        };



        /// <summary>
        /// Resolves the type of <paramref name="element"/>, which the model info declares with an
        /// <c>elementTypeSpecifier</c> child or an <c>elementType</c> attribute, or with the <c>typeSpecifier</c> child or
        /// <c>type</c> attribute that the model info schema deprecates. The first of these forms that is present, in that
        /// order, declares the type; a list or interval that gives no element or point type declares nothing.
        /// </summary>
        /// <param name="element">The element of a class in the model info.</param>
        /// <param name="provider">The provider that resolves the models and types.</param>
        /// <param name="typeSpecifier">The type of the element, when it can be resolved.</param>
        /// <param name="error">Why the type cannot be resolved, when it cannot.</param>
        /// <returns>Whether the type can be resolved.</returns>
        internal static bool TryGetTypeSpecifierForElement(
            this ClassInfoElement element,
            IModelProvider provider,
            [NotNullWhen(true)] out Elm.TypeSpecifier? typeSpecifier,
            [NotNullWhen(false)] out string? error)
        {
            var declared = new object?[] { element.elementTypeSpecifier, element.elementType, element.typeSpecifier, element.type }
                .FirstOrDefault(form => form is not (null
                    or Model.ListTypeSpecifier { elementTypeSpecifier: null, elementType: null }
                    or Model.IntervalTypeSpecifier { pointTypeSpecifier: null, pointType: null }));

            if (declared is null)
            {
                typeSpecifier = null;
                error = $"Element {element.name} does not have any declared type.";
                return false;
            }

            var resolved = declared is Model.TypeSpecifier specifier
                ? specifier.TryResolve(provider, out typeSpecifier, out var reason)
                : provider.TryResolveTypeName((string)declared, out typeSpecifier, out reason);
            error = resolved ? null : $"The type of element {element.name} could not be resolved: {reason}.";
            return resolved;
        }

        /// <summary>
        /// Converts a model type specifier to ELM, checking that every model and type it names exists. A kind of specifier
        /// the translator does not support is reported as a reason, like any other.
        /// </summary>
        private static bool TryResolve(
            this Model.TypeSpecifier specifier,
            IModelProvider provider,
            [NotNullWhen(true)] out Elm.TypeSpecifier? result,
            [NotNullWhen(false)] out string? reason)
        {
            result = null;
            reason = null;
            switch (specifier)
            {
                case Model.NamedTypeSpecifier named:
                    var modelName = string.IsNullOrEmpty(named.@namespace) ? named.modelName : named.@namespace;
                    if (string.IsNullOrEmpty(modelName))
                    {
                        reason = $"the type {named.name} names no model";
                        return false;
                    }
                    return provider.TryResolveTypeName($"{modelName}.{named.name}", out result, out reason);

                case Model.ListTypeSpecifier list:
                    if (!TryResolveNestedOrNamed(list.elementTypeSpecifier, list.elementType, "a list type gives no element type", out var elementType, out reason))
                        return false;
                    result = new Elm.ListTypeSpecifier { elementType = elementType };
                    return true;

                case Model.IntervalTypeSpecifier interval:
                    if (!TryResolveNestedOrNamed(interval.pointTypeSpecifier, interval.pointType, "an interval type gives no point type", out var pointType, out reason))
                        return false;
                    result = new Elm.IntervalTypeSpecifier { pointType = pointType };
                    return true;

                case Model.ChoiceTypeSpecifier choice:
                    if (choice.choice is not { Length: > 0 } alternatives)
                    {
                        reason = "a choice type gives no choices";
                        return false;
                    }
                    var resolved = new List<Elm.TypeSpecifier>();
                    foreach (var alternative in alternatives)
                    {
                        if (!alternative.TryResolve(provider, out var resolvedAlternative, out reason))
                            return false;
                        resolved.Add(resolvedAlternative);
                    }
                    result = new Elm.ChoiceTypeSpecifier { choice = [.. resolved] };
                    return true;

                case Model.TupleTypeSpecifier tuple:
                    var elements = new List<TupleElementDefinition>();
                    foreach (var tupleElement in (tuple.element ?? []).OrderBy(e => e.name))
                    {
                        if (tupleElement.elementType is null)
                        {
                            reason = $"the tuple element {tupleElement.name} gives no type";
                            return false;
                        }
                        if (!tupleElement.elementType.TryResolve(provider, out var tupleElementType, out reason))
                            return false;
                        elements.Add(new TupleElementDefinition { name = tupleElement.name, elementType = tupleElementType });
                    }
                    result = new Elm.TupleTypeSpecifier { element = [.. elements] };
                    return true;

                case Model.ParameterTypeSpecifier parameter:
                    result = parameter.ToElm();
                    return true;

                default:
                    reason = $"the translator does not support model type specifiers of kind {specifier.GetType().Name}";
                    return false;
            }

            bool TryResolveNestedOrNamed(Model.TypeSpecifier? nested, string? name, string missing,
                [NotNullWhen(true)] out Elm.TypeSpecifier? type, [NotNullWhen(false)] out string? why)
            {
                if (nested is not null)
                    return nested.TryResolve(provider, out type, out why);
                if (name is not null)
                    return provider.TryResolveTypeName(name, out type, out why);
                type = null;
                why = missing;
                return false;
            }
        }

        /// <summary>
        /// Resolves a type name qualified with the name of its model, such as <c>FHIR.Observation</c>, checking that the
        /// model is available and declares the type.
        /// </summary>
        private static bool TryResolveTypeName(
            this IModelProvider provider,
            string qualifiedName,
            [NotNullWhen(true)] out Elm.TypeSpecifier? type,
            [NotNullWhen(false)] out string? reason)
        {
            type = null;
            var dot = qualifiedName.IndexOf('.');
            if (dot <= 0)
            {
                reason = $"the type name {qualifiedName} is not qualified with a model";
                return false;
            }

            var modelName = qualifiedName[..dot];
            var typeName = qualifiedName[(dot + 1)..];
            ModelInfo? model;
            try
            {
                if (!provider.TryGetModelFromName(modelName, out model))
                {
                    reason = $"model {modelName} is not available";
                    return false;
                }
            }
            catch (ArgumentException e)
            {
                // The provider cannot tell which model is meant, for example when two versions of it are loaded.
                reason = e.Message;
                return false;
            }
            if (!model.TryGetTypeInfoFor(typeName, out var typeInfo) || typeInfo!.GetNameFromTypeInfo() is not { } canonicalName)
            {
                reason = $"model {modelName} has no type {typeName}";
                return false;
            }

            // The name as the model declares it, without the model prefix a name may carry.
            type = model.MakeQualifiedTypeName(canonicalName).ToNamedType();
            reason = null;
            return true;
        }



        /// <summary>
        /// The profile a retrieve of <paramref name="type"/> names as its template: the <c>identifier</c> the model gives the
        /// type, or null when it gives none.
        /// </summary>
        internal static string? GetTemplateId(this IModelProvider provider, Elm.NamedTypeSpecifier type)
        {
            var (_, typeInfo) = provider.FindTypeInfoByNamedType(type);
            return typeInfo is ClassInfo { identifier: { Length: > 0 } identifier } ? identifier : null;
        }

        /// <summary>
        /// Whether <paramref name="type"/> is a class the model declares not retrievable, so that a retrieve cannot name
        /// it. A type that is not a class, such as the <c>Any</c> a type that could not be resolved falls back to, is
        /// reported where it is resolved.
        /// </summary>
        internal static bool IsUnretrievableClass(this IModelProvider provider, Elm.NamedTypeSpecifier type) =>
            provider.FindTypeInfoByNamedType(type).Type is ClassInfo { retrievable: false };

        /// <summary>
        /// The primary code path the model declares for <paramref name="type"/>, or null when it
        /// declares none.
        /// </summary>
        internal static string? GetPrimaryCodePath(this IModelProvider provider, Elm.NamedTypeSpecifier type)
        {
            var (_, typeInfo) = provider.FindTypeInfoByNamedType(type);
            return typeInfo is ClassInfo { primaryCodePath: var path } && !string.IsNullOrWhiteSpace(path)
                ? path
                : null;
        }

        /// <summary>
        /// Gets the basetype for the given type, or null if it is the root of the inheritance chain.
        /// </summary>
        /// <exception cref="InvalidOperationException">If the type could not be found.</exception>
        public static Elm.NamedTypeSpecifier? GetBaseType(IModelProvider provider, Elm.TypeSpecifier type)
        {
            if (type is Elm.NamedTypeSpecifier nts)
            {
                var (_, typeInfo) = provider.FindTypeInfoByNamedType(nts);

                var subtypeBaseTypeName = typeInfo!.baseType;

                if (subtypeBaseTypeName is not null)
                {
                    if (provider.TryGetTypeSpecifierForQualifiedName(subtypeBaseTypeName, out var subtypeBaseType))
                        return subtypeBaseType!;
                }
                    return null;  // root of the inheritance chain.
            }
            else
            {
                // not a named type, so the knowledge about inheritance is not available in the modelinfo, and we
                // have some hard-coded choices here.
                return type switch
                {
                    Elm.ListTypeSpecifier => SystemTypes.AnyType,
                    Elm.IntervalTypeSpecifier => SystemTypes.AnyType,
                    Elm.ChoiceTypeSpecifier => SystemTypes.AnyType,
                    Elm.TupleTypeSpecifier => SystemTypes.AnyType,
                    _ => throw new InvalidOperationException($"Cannot determine the base type for unknown type specifier type '{type.GetType()}'.")
                };
            }
        }


        /// <summary>
        /// Determines whether instances of <paramref name="subType"/> is a subtype of <paramref name="superType"/>.
        /// </summary>
        /// <remarks>
        /// Note that the Any type is considered a supertype of all types, even if they are not declared in any model (e.g., List, Interval).
        /// </remarks>
        /// <seealso href="https://cql.hl7.org/03-developersguide.html#type-testing" />
        internal static bool IsSubtypeOf(this Elm.TypeSpecifier subType, Elm.TypeSpecifier superType, IModelProvider provider) =>
            superType == subType || IsProperSubtypeOf(subType, superType, provider);

        /// <summary>
        /// Determines whether instances of <paramref name="subType"/> is a proper subtype of <paramref name="superType"/>.
        /// </summary>
        /// <remarks>
        /// Note that the Any type is considered a supertype of all types, even if they are not declared in any model (e.g., List, Interval).
        /// </remarks>
        /// <seealso href="https://cql.hl7.org/03-developersguide.html#type-testing" />
        internal static bool IsProperSubtypeOf(this Elm.TypeSpecifier subType, Elm.TypeSpecifier superType, IModelProvider provider)
        {
            if (superType == SystemTypes.AnyType)
                return true;
            if (subType is Elm.NamedTypeSpecifier subtypeNT && superType is Elm.NamedTypeSpecifier)
            {
                var baseType = GetBaseType(provider, subtypeNT);
                if (baseType is not null)
                {
                    if (baseType == superType)
                        return true;
                    else
                        return baseType.IsSubtypeOf(superType, provider);
                }
                else
                    return false;
            }
            else if (subType is Elm.ListTypeSpecifier subList && superType is Elm.ListTypeSpecifier superList)
            {
                // covariance on lists
                return subList.elementType.IsSubtypeOf(superList.elementType, provider);
            }
            else if (subType is Elm.IntervalTypeSpecifier intervalSub && superType is Elm.IntervalTypeSpecifier intervalSuper)
            {
                // covariance on intervals
                return intervalSub.pointType.IsSubtypeOf(intervalSuper.pointType, provider);
            }
            else if (subType is Elm.ChoiceTypeSpecifier && superType is Elm.ChoiceTypeSpecifier)
            {
                // The referred section on type testing does not mention choice types, so we'll take the easy
                // road and assume there is no subtype relationship defined for choices.
                return false;
            }
            else if (subType is Elm.TupleTypeSpecifier tupleSub && superType is Elm.TupleTypeSpecifier tupleSuper)
            {
                if (tupleSuper.element.Length == tupleSub.element.Length)
                {
                    return tupleSuper.element.Zip(tupleSub.element, (sup, sub) =>
                        sub.elementType.IsSubtypeOf(sup.elementType, provider) &&
                        sup.name == sub.name).All(b => b);
                }
                else
                    return false;
            }
            else
                return false;
        }
    }
}
