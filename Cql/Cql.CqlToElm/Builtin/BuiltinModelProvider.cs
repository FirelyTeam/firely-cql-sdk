/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Model;
using ModelInfo = Hl7.Cql.Model.ModelInfo;

namespace Hl7.Cql.CqlToElm.Builtin
{
    internal class BuiltinModelProvider : IModelProvider
    {
        public BuiltinModelProvider(params ModelInfo[] models)
        {
            foreach (var model in models)
                Add(model);
            CheckConversionTargets();
        }

        private Dictionary<string, Dictionary<string, ModelInfo>> ModelsByUriAndVersion { get; } = new();

        // The conversions each class declares itself, by its qualified name, and then by the type it converts to.
        private Dictionary<string, Dictionary<string, ModelConversion>> DeclaredConversions { get; } = new();

        // The base type of each class, both by their qualified names.
        private Dictionary<string, string> BaseTypes { get; } = new();

        // The name of the model that declares each type, by the qualified name of the type. Both names can contain a
        // dot, so the model cannot be read from the qualified name.
        private Dictionary<string, string> ModelNames { get; } = new();

        // TODO: test with multiple versions of the same model; maybe don't support that
        public IEnumerable<TypeInfo> AllTypes => ModelsByUriAndVersion.Values
            .SelectMany(versions => versions.Values
                .SelectMany(model => model.typeInfo ?? []));

        public IModelProvider Add(ModelInfo model)
        {
            if (model.requiredModelInfo is not null)
                CheckRequiredModels(model.name, model.requiredModelInfo);

            if (!ModelsByUriAndVersion.TryGetValue(model.url, out var modelsByVersion))
            {
                modelsByVersion = new Dictionary<string, ModelInfo>();
                ModelsByUriAndVersion.Add(model.url, modelsByVersion);
            }
            modelsByVersion!.Add(model.version, model);
            var namedTypes = (model.typeInfo ?? []).Where(type => type.GetNameFromTypeInfo() is not null).ToArray();
            foreach (var typeInfo in namedTypes)
                ModelNames.TryAdd(model.QualifiedNameOf(typeInfo), model.name);
            // The class a conversion is from, looked up among the classes only: a simple type of the model can carry
            // the same name without its prefix, as xs.base64Binary does next to FHIR.base64Binary in FHIR 1.6.
            var classesByName = namedTypes.OfType<ClassInfo>()
                .GroupBy(model.QualifiedNameOf)
                .ToDictionary(classes => classes.Key, classes => classes.First());
            foreach (var (name, classInfo) in classesByName)
            {
                if (classInfo.baseType is { } baseType)
                    BaseTypes.TryAdd(name, baseType);
            }

            foreach (var conversionInfo in model.conversionInfo ?? [])
            {
                var fromType = typeName(conversionInfo.fromType, conversionInfo.fromTypeSpecifier, "from");
                var fromName = fromType.StartsWith(model.name + ".", StringComparison.Ordinal)
                    ? fromType
                    : $"{model.name}.{fromType}";
                if (!classesByName.ContainsKey(fromName))
                    throw unusable($"converts from {fromType}, which is not a class of the model");

                var toType = typeName(conversionInfo.toType, conversionInfo.toTypeSpecifier, "to");
                if (!toType.Contains('.'))
                    throw unusable($"converts to {toType}, which is not qualified with a model");

                if (!DeclaredConversions.TryGetValue(fromName, out var conversions))
                    DeclaredConversions.Add(fromName, conversions = new());
                if (!conversions.TryAdd(toType, new(fromName, toType, conversionInfo.functionName, model.name)))
                    throw new InvalidOperationException($"The conversion from {fromType} to {toType} is already defined by {conversions[toType].Function}");

                string typeName(string? name, Model.TypeSpecifier? specifier, string direction) =>
                    TypeNameOf(specifier, name)?.Trim() is { Length: > 0 } type
                        ? type
                        : throw unusable($"gives no type to convert {direction}, or one of a kind the translator does not support");

                InvalidOperationException unusable(string problem) =>
                    UnusableConversion(conversionInfo.functionName, model.name, problem);
            }
            return this;
        }

        /// <summary>
        /// Checks that every conversion converts to a type of one of the models. Call it when all models have been added:
        /// a conversion can be to a type of a model that is added later.
        /// </summary>
        /// <exception cref="InvalidOperationException">A conversion is to a type that no model declares.</exception>
        internal void CheckConversionTargets()
        {
            if (DeclaredConversions.Values.SelectMany(conversions => conversions.Values).FirstOrDefault(conversion => !HasKnownTarget(conversion)) is { } unknown)
                throw UnusableConversion(unknown.Function, unknown.Model, $"converts to {unknown.To}, which is not a type of any of the models that are loaded");
        }

        // Whether a model declares the type a conversion is to, or for a list or an interval the type it is of. The points
        // of an interval are of a named type: there are no intervals of lists or of intervals.
        private bool HasKnownTarget(ModelConversion conversion)
        {
            var type = conversion.To;
            while (tryUnwrap("List<"))
            {
            }
            tryUnwrap("Interval<");
            return ModelNames.ContainsKey(type);

            bool tryUnwrap(string kind)
            {
                if (!type.StartsWith(kind, StringComparison.Ordinal) || !type.EndsWith('>'))
                    return false;
                type = type[kind.Length..^1];
                return true;
            }
        }

        private static InvalidOperationException UnusableConversion(string function, string model, string problem) =>
            new($"The conversion by {function} in model {model} {problem}.");

        // The type a specifier gives, written as the fromType and toType attributes write it, such as System.Quantity or
        // Interval<System.Quantity>; null for a kind of type that a conversion cannot be looked up by. The specifier wins
        // over a type name beside it, which is read only when there is no specifier.
        private static string? TypeNameOf(Model.TypeSpecifier? specifier, string? typeName)
        {
            return specifier switch
            {
                null => typeName,
                Model.NamedTypeSpecifier { name: null or "" } => null,
                // The name can repeat the model, as in namespace="FHIR" name="FHIR.Quantity".
                Model.NamedTypeSpecifier named => named.NamespaceOrModelName() is { } modelName && !named.name.StartsWith(modelName + ".", StringComparison.Ordinal)
                    ? $"{modelName}.{named.name}"
                    : named.name,
                Model.ListTypeSpecifier list => generic("List", list.elementTypeSpecifier, list.elementType),
                Model.IntervalTypeSpecifier interval => generic("Interval", interval.pointTypeSpecifier, interval.pointType),
                _ => null
            };

            static string? generic(string kind, Model.TypeSpecifier? nested, string? name) =>
                TypeNameOf(nested, name) is { } argument ? $"{kind}<{argument}>" : null;
        }

        private void CheckRequiredModels(string name, Model.ModelSpecifier[] requiredModelInfo)
        {
            foreach (var requiredModel in requiredModelInfo)
            {
                if (!TryGetModelFromName(requiredModel.name, out var _, requiredModel.version))
                    throw new ArgumentException($"Model {name} depends on model {requiredModel.name} which has not yet been added to the provider.");
            }
        }

        public bool TryGetModelFromUri(string uri, [NotNullWhen(true)] out ModelInfo? model, string? version = null)
        {
            if (ModelsByUriAndVersion.TryGetValue(uri, out var modelsByVersion))
            {
                if (!string.IsNullOrWhiteSpace(version))
                {
                    return modelsByVersion!.TryGetValue(version, out model);
                }
                else if (modelsByVersion.Count == 1)
                {
                    model = modelsByVersion.Values.Single();
                    return true;
                }
                else
                    throw new ArgumentException($"More than one version of model {uri} is available.  In this case, {nameof(version)} must be specified.", nameof(version));
            }

            model = null;
            return false;
        }

        public bool TryGetModelFromName(string name, [NotNullWhen(true)] out ModelInfo? model, string? version = null)
        {
            var models = ModelsByUriAndVersion.Values.SelectMany(dict => dict.Values);
            var eligibleModels = models
                .Where(m => m.name == name)
                .Where(m => string.IsNullOrEmpty(version) || m.version == version).ToList();

            if (eligibleModels.Count > 1)
            {
                if (string.IsNullOrWhiteSpace(version))
                    throw new ArgumentException($"More than one version of model with name {name} is available.  In this case, {nameof(version)} must be specified.", nameof(version));
                else
                    throw new ArgumentException($"More than one version of model with name {name} is available.", nameof(name));
            }
            else
            {
                model = eligibleModels.SingleOrDefault();
                return model is not null;
            }
        }

        /// <inheritdoc/>
        /// <remarks>
        /// FHIR has simple types like Quantity which have derived types like Age. There is a conversion from
        /// FHIR.Quantity to System.Quantity, but none for Age. Nevertheless, the conversion should be called. The base
        /// types are followed when a conversion is looked up, so a base type may be in another model, loaded before or
        /// after this one.
        /// </remarks>
        IEnumerable<ModelConversion> IModelProvider.FindConversions(string fromQualifiedTypeName)
        {
            for (var type = fromQualifiedTypeName; type is not null; type = BaseTypes.GetValueOrDefault(type))
            {
                if (!DeclaredConversions.TryGetValue(type, out var conversions))
                    continue;
                foreach (var conversion in conversions.Values)
                    yield return conversion;
            }
        }

        /// <inheritdoc/>
        string? IModelProvider.ModelNameOf(string qualifiedTypeName) => ModelNames.GetValueOrDefault(qualifiedTypeName);

        public bool TryGetConversionFunctionName(string fromQualifiedTypeName, string toQualifiedTypeName, [NotNullWhen(true)] out string? conversionFunctionName)
        {
            conversionFunctionName = ((IModelProvider)this).FindConversions(fromQualifiedTypeName)
                .FirstOrDefault(conversion => conversion.To == toQualifiedTypeName)?.Function;
            return conversionFunctionName is not null;
        }

        public bool TryGetConversionFunctions(string fromQualifiedTypeName, [NotNullWhen(true)] out (string To, string Function)[]? conversions)
        {
            conversions = ((IModelProvider)this).FindConversions(fromQualifiedTypeName)
                .DistinctBy(conversion => conversion.To)
                .Select(conversion => (conversion.To, conversion.Function))
                .ToArray();
            if (conversions.Length > 0)
                return true;
            conversions = null;
            return false;
        }
    }
}
