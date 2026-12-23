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

        private Dictionary<string, Dictionary<string, string>> ConversionFunctions { get; } = new();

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
            var declared = new List<(ConversionInfo conversionInfo, ClassInfo fromClass)>();
            foreach (var conversionInfo in model.conversionInfo ?? [])
            {
                var fromName = conversionInfo.fromType.StartsWith(model.name + ".", StringComparison.Ordinal)
                    ? conversionInfo.fromType
                    : $"{model.name}.{conversionInfo.fromType}";
                if (classesByName.TryGetValue(fromName, out var fromClass))
                    declared.Add((conversionInfo, fromClass));
            }

            foreach (var (conversionInfo, fromClass) in declared)
            {
                if (!conversionsFrom(fromClass).TryAdd(conversionInfo.toType, conversionInfo.functionName))
                    throw new InvalidOperationException($"The conversion from {conversionInfo.fromType} to {conversionInfo.toType} is already defined by {conversionInfo.functionName}");
            }

            // FHIR has simple types like Quantity which have derived types like Age.
            // There is a conversion from FHIR.Quantity to System.Quantity,
            // but none for Age.  Nevertheless, the conversion should be called.
            // A derived type that declares a conversion to the same type itself, as FHIR.positiveInt does to
            // System.Integer in FHIR 3.0.1, keeps its own.
            foreach (var (conversionInfo, fromClass) in declared)
            {
                foreach (var derived in model.FindDerivedTypes(fromClass).OfType<ClassInfo>())
                    conversionsFrom(derived).TryAdd(conversionInfo.toType, conversionInfo.functionName);
            }
            return this;

            Dictionary<string, string> conversionsFrom(ClassInfo fromClass)
            {
                var qualified = model.QualifiedNameOf(fromClass);
                if (!ConversionFunctions.TryGetValue(qualified, out var toFunctions))
                {
                    toFunctions = new();
                    ConversionFunctions.Add(qualified, toFunctions);
                }
                return toFunctions;
            }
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

        public bool TryGetConversionFunctionName(string fromQualifiedTypeName, string toQualifiedTypeName, [NotNullWhen(true)] out string? conversionFunctionName)
        {
            if (ConversionFunctions.TryGetValue(fromQualifiedTypeName, out var toFunctions)
                && toFunctions.TryGetValue(toQualifiedTypeName, out conversionFunctionName)) {
                return true;
            }
            conversionFunctionName = null;
            return false;
        }

        public bool TryGetConversionFunctions(string fromQualifiedTypeName, [NotNullWhen(true)] out (string To, string Function)[]? conversions)
        {
            if (ConversionFunctions.TryGetValue(fromQualifiedTypeName, out var toFunctions))
            {
                conversions = toFunctions
                    .Select(kvp => (kvp.Key, kvp.Value))
                    .ToArray();
                return true;
            }
            conversions = null;
            return false;

        }
    }
}
