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
        }

        private Dictionary<string, Dictionary<string, ModelInfo>> ModelsByUriAndVersion { get; } = new();

        // The conversions each class declares itself, by its qualified name: the function by the type it converts to.
        private Dictionary<string, Dictionary<string, string>> DeclaredConversions { get; } = new();

        // The base type of each class, both by their qualified names.
        private Dictionary<string, string> BaseTypes { get; } = new();

        // TODO: test with multiple versions of the same model; maybe don't support that
        public IEnumerable<TypeInfo> AllTypes => ModelsByUriAndVersion.Values
            .SelectMany(versions => versions.Values
                .SelectMany(model => model.typeInfo));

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
            // The class a conversion is from, looked up among the classes only: a simple type of the model can carry
            // the same name without its prefix, as xs.base64Binary does next to FHIR.base64Binary in FHIR 1.6.
            var classesByName = (model.typeInfo ?? []).OfType<ClassInfo>()
                .GroupBy(model.QualifiedNameOf)
                .ToDictionary(classes => classes.Key, classes => classes.First());
            foreach (var (name, classInfo) in classesByName)
            {
                if (classInfo.baseType is { } baseType)
                    BaseTypes.TryAdd(name, baseType);
            }

            foreach (var conversionInfo in model.conversionInfo ?? [])
            {
                var fromName = conversionInfo.fromType.StartsWith(model.name + ".", StringComparison.Ordinal)
                    ? conversionInfo.fromType
                    : $"{model.name}.{conversionInfo.fromType}";
                if (!classesByName.ContainsKey(fromName))
                    continue;

                if (!DeclaredConversions.TryGetValue(fromName, out var toFunctions))
                    DeclaredConversions.Add(fromName, toFunctions = new());
                if (!toFunctions.TryAdd(conversionInfo.toType, conversionInfo.functionName))
                    throw new InvalidOperationException($"The conversion from {conversionInfo.fromType} to {conversionInfo.toType} is already defined by {conversionInfo.functionName}");
            }
            return this;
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
            var visited = new HashSet<string>();
            for (var type = fromQualifiedTypeName; type is not null && visited.Add(type); type = BaseTypes.GetValueOrDefault(type))
            {
                if (!DeclaredConversions.TryGetValue(type, out var toFunctions))
                    continue;
                foreach (var (to, function) in toFunctions)
                    yield return new ModelConversion(to, function, type[..type.IndexOf('.')]);
            }
        }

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
