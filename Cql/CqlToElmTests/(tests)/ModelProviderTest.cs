/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.Model;

namespace Hl7.Cql.CqlToElm.Test
{
    [TestClass]
    public class ModelProviderTest
    {
        [TestMethod]
        public void LoadFHIRModel()
        {
            var provider = new BuiltinModelProvider(Models.ElmR1, Models.Fhir401);
            Assert.AreEqual("http://hl7.org/fhir", provider.GetModelFromName("FHIR", "4.0.1").url);
            Assert.AreEqual("urn:hl7-org:elm-types:r1", provider.GetModelFromName("System", "1.0.0").url);
        }
        [TestMethod]
        public void LoadBundledQICoreAndUSCoreModels()
        {
            var provider = new BuiltinModelProvider(
                Models.ElmR1, Models.USCore311, Models.QICore411, Models.USCore610, Models.QICore600);
            Assert.AreEqual("http://hl7.org/fhir/us/core", provider.GetModelFromName("USCore", "3.1.1").url);
            Assert.AreEqual("http://hl7.org/fhir/us/qicore", provider.GetModelFromName("QICore", "4.1.1").url);
            Assert.AreEqual("http://hl7.org/fhir/us/core", provider.GetModelFromName("USCore", "6.1.0").url);
            Assert.AreEqual("http://hl7.org/fhir/us/qicore", provider.GetModelFromName("QICore", "6.0.0").url);
        }
        [TestMethod]
        public void FHIRClassesThatInheritAConversion()
        {
            var provider = new BuiltinModelProvider(Models.ElmR1, Models.Fhir401);
            var fhirModel = provider.GetModelFromName("FHIR", "4.0.1");
            var converting = fhirModel.conversionInfo.Select(conversion => conversion.fromType).ToHashSet();

            var inherited = fhirModel.typeInfo.OfType<ClassInfo>()
                .Where(type => !converting.Contains($"FHIR.{type.name}"))
                .Select(type => provider.TryGetConversionFunctions($"FHIR.{type.name}", out var conversions)
                    ? $"{type.name}: {conversions.Single().Function}"
                    : null)
                .OfType<string>();

            inherited.Should().BeEquivalentTo(
                "Age: FHIRHelpers.ToQuantity", "Count: FHIRHelpers.ToQuantity", "Distance: FHIRHelpers.ToQuantity",
                "Duration: FHIRHelpers.ToQuantity", "MoneyQuantity: FHIRHelpers.ToQuantity", "SimpleQuantity: FHIRHelpers.ToQuantity",
                "code: FHIRHelpers.ToString", "id: FHIRHelpers.ToString", "markdown: FHIRHelpers.ToString",
                "canonical: FHIRHelpers.ToString", "oid: FHIRHelpers.ToString", "url: FHIRHelpers.ToString", "uuid: FHIRHelpers.ToString",
                "positiveInt: FHIRHelpers.ToInteger", "unsignedInt: FHIRHelpers.ToInteger");
        }
        [TestMethod]
        public void AllTypesOfAModelWithoutTypes()
        {
            var empty = new ModelInfo { name = "Empty", version = "1", url = "urn:Empty" };
            var provider = new BuiltinModelProvider(Models.ElmR1, empty);
            provider.AllTypes.Should().Equal(Models.ElmR1.typeInfo);
        }
        [TestMethod]
        public void FHIRConversionAgeToQuantity()
        {
            var provider = new BuiltinModelProvider(Models.ElmR1, Models.Fhir401);
            provider.TryGetConversionFunctionName("FHIR.Age", "System.Quantity", out var funcName)
                .Should().BeTrue();
            funcName.Should().Be("FHIRHelpers.ToQuantity");
        }
    }
}
