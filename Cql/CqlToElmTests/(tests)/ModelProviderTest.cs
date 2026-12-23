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
        public void FHIRQuantityDerivedTypes()
        {
            var provider = new BuiltinModelProvider(Models.ElmR1, Models.Fhir401);
            var fhirModel = provider.GetModelFromName("FHIR", "4.0.1");
            var quantityType = fhirModel.FindTypeInfo("Quantity");

            var qc = quantityType.Should().BeOfType<ClassInfo>().Subject;
            var ageType = fhirModel.FindTypeInfo("Age");
            var ac = ageType.Should().BeOfType<ClassInfo>().Subject;
            var derived = provider.FindDerivedTypes(fhirModel, qc).ToArray();
            derived.Should().HaveCount(6);
            derived.Any(t => t.Name == ac.Name).Should().BeTrue();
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
