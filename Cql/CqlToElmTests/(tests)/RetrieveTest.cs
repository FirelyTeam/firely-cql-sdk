/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Compiler;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Packaging;
using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;

namespace Hl7.Cql.CqlToElm.Test
{
    [TestClass]
    public class RetrieveTest : Base
    {
        [TestMethod]
        public async Task Retrieve_AllTerms()
        {
            var cqlToolkit = CreateCqlToolkit();
            var cqlLibraryString = CqlLibraryString.Parse("""
                                                          library RetrieveTest version '1.0.0'

                                                          using FHIR version '4.0.1'

                                                          valueset "terminology": 'http://fire.ly/ValueSet/Test'

                                                          context Patient

                                                          define private Retrieve_AllTerms: [Patient->Condition: code in "terminology"]
                                                          """);
            var library = cqlToolkit.MakeLibrary(cqlLibraryString.Cql);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(2, library.statements.Length);
            Assert.IsNotNull(library.statements[1].expression.localId);
            Assert.IsNotNull(library.statements[1].expression.locator);
            Assert.IsInstanceOfType(library.statements[1].expression, typeof(Retrieve));
            {
                var retrieve = (Retrieve)library.statements[1].expression;
                Assert.IsNotNull(retrieve.context);
                Assert.IsInstanceOfType(retrieve.context, typeof(ExpressionRef));
                {
                    var contextRef = (ExpressionRef)retrieve.context;
                    Assert.AreEqual("Patient", contextRef.name);
                }
                Assert.AreEqual("{http://hl7.org/fhir}Condition", retrieve.dataType?.Name);
                Assert.AreEqual("http://hl7.org/fhir/StructureDefinition/Condition", retrieve.templateId);
                Assert.AreEqual("code", retrieve.codeProperty);
                Assert.AreEqual("in", retrieve.codeComparator);
                Assert.IsNotNull(retrieve.codes);
                Assert.IsInstanceOfType(retrieve.codes, typeof(ValueSetRef));
                {
                    var valueSetRef = (ValueSetRef)retrieve.codes;
                    Assert.AreEqual("terminology", valueSetRef.name);
                }

                var valueSets = await (new[]
                                          {
                                              new ValueSet
                                              {
                                                  Id = "http://fire.ly/ValueSet/Test",
                                                  Url = "http://fire.ly/ValueSet/Test",
                                                  Expansion = new ValueSet.ExpansionComponent
                                                  {
                                                      Contains = new List<ValueSet.ContainsComponent>
                                                      {
                                                          new ValueSet.ContainsComponent
                                                          {
                                                              Code = "code1",
                                                              System = "http://fire.ly/CodeSystem/Test"
                                                          }
                                                      }
                                                  }
                                              }
                                          }.ToValueSetDictionaryAsync());

                var bundle = new Bundle
                {
                    Entry = new List<Bundle.EntryComponent>
                    {
                        new Bundle.EntryComponent
                        {
                            Resource = new Condition
                            {
                                Id = "1"
                            }
                        },
                        new Bundle.EntryComponent
                        {
                            Resource = new Condition
                            {
                                Id = "2",
                                Code = new CodeableConcept
                                {
                                    Coding = new List<Coding>
                                    {
                                        new Coding { Code = "code1", System = "http://fire.ly/CodeSystem/Test" }
                                    }
                                }
                            }
                        }
                    }
                };

                using var librarySetInvoker = cqlToolkit.CreateLibrarySetInvoker();
                var result = librarySetInvoker.InvokeLibraryDefinition(
                    FhirCqlContext.ForBundle(bundle, valueSets: valueSets),
                    cqlLibraryString.LibraryIdentifier, "Retrieve_AllTerms");
                var conditions = result as IEnumerable<Condition>;
                Assert.IsNotNull(conditions);
                var ids = conditions.Select(c => c.Id).ToArray();
                Assert.AreEqual(1, ids.Length);
                Assert.AreEqual("2", ids[0]);
            }
        }


        [TestMethod]
        public void Retrieve_RelatedContext_ReferencesTheExpression()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define "Mother": singleton from ([RelatedPerson])
                define "Mother Observations": ["Mother" -> Observation]
                """);
            var retrieve = (Retrieve)lib.statements.Single(s => s.name == "Mother Observations").expression;
            var contextRef = retrieve.context.Should().BeOfType<ExpressionRef>().Subject;
            contextRef.name.Should().Be("Mother");
            contextRef.libraryName.Should().BeNull();
            contextRef.resultTypeName.Should().Be(new System.Xml.XmlQualifiedName("{http://hl7.org/fhir}RelatedPerson"));
        }

        [TestMethod]
        public void Retrieve_RelatedContext_Unresolved_IsReported()
        {
            CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define "Observations": ["Unknown" -> Observation]
                """,
                "Could not resolve identifier Unknown in the current library.");
        }

        [TestMethod]
        public void Retrieve_RelatedContext_SelfReference_IsReported()
        {
            CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                context Patient
                define "Obs": ["Obs" -> Observation]
                """,
                "Cannot resolve reference to expression or function a because it results in a circular reference.");
        }

        [TestMethod]
        public void Retrieve_FilteredByCode()
        {
            var cqlToolkit = CreateCqlToolkit();
            var cqlLibraryString = CqlLibraryString.Parse("""
                                                          library FilteredRetrieve version '1.0.0'

                                                          using FHIR version '4.0.1'
                                                          codesystem LOINC: 'http://loinc.org'
                                                          code "Body height": '8302-2' from LOINC

                                                          define "Body height observations":
                                                              [Observation: "Body height"]
                                                          """);
            var lib = cqlToolkit.MakeLibrary(cqlLibraryString.Cql);

            var r = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Retrieve>();
            r.Should().NotBeNull();

            Assert.AreEqual(1, lib.codeSystems.Length);
            Assert.AreEqual(1, lib.codes.Length);
            Assert.AreEqual(1, lib.statements.Length);
            Assert.IsInstanceOfType(lib.statements[0].expression, typeof(Retrieve));

            var retrieve = (Retrieve)lib.statements[0].expression;
            Assert.AreEqual("code", retrieve.codeProperty);
            Assert.AreEqual("~", retrieve.codeComparator);
            Assert.IsNotNull(retrieve.codes);
            Assert.IsInstanceOfType(retrieve.codes, typeof(ToList));

            var toList = (ToList)retrieve.codes;
            Assert.IsInstanceOfType(toList.operand, typeof(CodeRef));

            var codeRef = (CodeRef)toList.operand;
            Assert.AreEqual("Body height", codeRef.name);

            using var librarySetInvoker = cqlToolkit.CreateLibrarySetInvoker();

            var bundle = new Bundle
            {
                Entry = new List<Bundle.EntryComponent>
                {
                    new Bundle.EntryComponent
                    {
                        Resource = new Observation
                        {
                            Id = "1",
                            Code = new CodeableConcept
                            {
                                Coding = new List<Coding>
                                {
                                    new Coding { Code = "8302-2", System = "http://loinc.org" }
                                }
                            }
                        }
                    },
                    new Bundle.EntryComponent
                    {
                        Resource = new Observation
                        {
                            Id = "2",
                            Code = new CodeableConcept
                            {
                                Coding = new List<Coding>
                                {
                                    new Coding { Code = "29463-7", System = "http://loinc.org" }
                                }
                            }
                        }
                    }
                }
            };

            var result = librarySetInvoker.InvokeLibraryDefinition(
                FhirCqlContext.ForBundle(bundle),
                cqlLibraryString.LibraryIdentifier, "Body height observations");

            result.Should().NotBeNull();
            Assert.IsInstanceOfType(result, typeof(IEnumerable<Observation>));
            var observations = (IEnumerable<Observation>)result;
            Assert.AreEqual(1, observations.Count());
        }

        [TestMethod]
        public void Retrieve_FilteredByCodeList()
        {
            var cqlToolkit = CreateCqlToolkit();
            var cqlLibraryString = CqlLibraryString.Parse("""
                                                          library Test version '1.0.0'
                                                          using FHIR version '4.0.1'
                                                          codesystem "LOINC": 'http://loinc.org'
                                                          code "Systolic BP": '8480-6' from "LOINC"
                                                          context Unfiltered
                                                          define q: from [Observation : { "Systolic BP" }] o return o.id
                                                          """);
            var lib = cqlToolkit.MakeLibrary(cqlLibraryString.Cql);

            Assert.IsNotNull(lib.statements);
            Assert.AreEqual(1, lib.statements.Length);

            var queryExpression = lib.statements[0].expression;
            Assert.IsNotNull(queryExpression);
            Assert.IsInstanceOfType(queryExpression, typeof(Query));

            var query = (Query)queryExpression;
            Assert.IsNotNull(query.source);
            Assert.AreEqual(1, query.source.Length);

            var aliasedQuerySource = query.source[0];
            Assert.IsNotNull(aliasedQuerySource.expression);
            Assert.IsInstanceOfType(aliasedQuerySource.expression, typeof(Retrieve));

            var retrieve = (Retrieve)aliasedQuerySource.expression;
            Assert.AreEqual("{http://hl7.org/fhir}Observation", retrieve.dataType?.Name);
            Assert.AreEqual("code", retrieve.codeProperty);
            Assert.AreEqual("in", retrieve.codeComparator);
            Assert.IsNotNull(retrieve.codes);
            Assert.IsInstanceOfType(retrieve.codes, typeof(Elm.List));

            var list = (Elm.List)retrieve.codes;
            Assert.IsNotNull(list.element);
            Assert.AreEqual(1, list.element.Length);
            Assert.IsInstanceOfType(list.element[0], typeof(CodeRef));

            var codeRef = (CodeRef)list.element[0];
            Assert.AreEqual("Systolic BP", codeRef.name);
        }

        [TestMethod]
        public void Retrieve_ValueSetWithoutCodePath_CarriesThePrimaryCodePath()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                valueset "terminology": 'http://fire.ly/ValueSet/Test'
                define "Conditions": [Condition: "terminology"]
                """);
            var retrieve = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Retrieve>();
            retrieve.codeProperty.Should().Be("code");
            retrieve.codeComparator.Should().Be("in");
            retrieve.codes.Should().BeOfType<ValueSetRef>();
        }

        [TestMethod]
        public void Retrieve_PrimaryCodePathIsTheModelsNotTheLiteralCode()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                codesystem "RxNorm": 'http://www.nlm.nih.gov/research/umls/rxnorm'
                code "Metformin": '6809' from "RxNorm"
                concept "Metformins": { "Metformin" }
                valueset "Statins": 'http://fire.ly/ValueSet/Statins'
                define "By code": [MedicationRequest: "Metformin"]
                define "By concept": [MedicationRequest: "Metformins"]
                define "By value set": [MedicationRequest: "Statins"]
                define "By code system": [MedicationRequest: "RxNorm"]
                define "Immunizations": [Immunization: "Statins"]
                define "Encounters": [Encounter: "Statins"]
                define "Patients": [Patient: "Statins"]
                """);
            var byName = lib.statements.ToDictionary(s => s.name, s => (Retrieve)s.expression);

            byName["By code"].codeProperty.Should().Be("medication");
            byName["By code"].codeComparator.Should().Be("~");
            byName["By code"].codes.Should().BeOfType<ToList>();

            byName["By concept"].codeProperty.Should().Be("medication");
            byName["By concept"].codeComparator.Should().Be("~");
            byName["By concept"].codes.Should().BeOfType<ToList>();

            byName["By value set"].codeProperty.Should().Be("medication");
            byName["By value set"].codeComparator.Should().Be("in");

            byName["By code system"].codeComparator.Should().Be("in");
            byName["By code system"].codes.Should().BeOfType<CodeSystemRef>();

            byName["Immunizations"].codeProperty.Should().Be("vaccineCode");
            byName["Encounters"].codeProperty.Should().Be("type");

            // Patient declares no primary code path.
            byName["Patients"].codeProperty.Should().BeNull();
            byName["Patients"].codeComparator.Should().Be("in");
        }

        [TestMethod]
        public void Retrieve_ExplicitCodePathAndComparatorAreKept()
        {
            var cqlToolkit = CreateCqlToolkit();
            var cqlLibraryString = CqlLibraryString.Parse("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                codesystem "RxNorm": 'http://www.nlm.nih.gov/research/umls/rxnorm'
                code "Metformin": '6809' from "RxNorm"
                valueset "terminology": 'http://fire.ly/ValueSet/Test'
                define "By category": [Observation: category ~ "Metformin"]
                define "By category in value set": [Observation: category in "terminology"]
                """);
            var lib = cqlToolkit.MakeLibrary(cqlLibraryString.Cql);
            var byName = lib.statements.ToDictionary(s => s.name, s => (Retrieve)s.expression);

            byName["By category"].codeProperty.Should().Be("category");
            byName["By category"].codeComparator.Should().Be("~");
            byName["By category"].codes.Should().BeOfType<ToList>();
            byName["By category in value set"].codeProperty.Should().Be("category");
            byName["By category in value set"].codeComparator.Should().Be("in");

            // The authored path is the one the SDK filters on.
            var bundle = new Bundle
            {
                Entry = new List<Bundle.EntryComponent>
                {
                    new Bundle.EntryComponent
                    {
                        Resource = new Observation
                        {
                            Id = "1",
                            Category = new List<CodeableConcept> { new CodeableConcept("http://www.nlm.nih.gov/research/umls/rxnorm", "6809") },
                            Code = new CodeableConcept("http://loinc.org", "1234-5")
                        }
                    },
                    new Bundle.EntryComponent
                    {
                        Resource = new Observation
                        {
                            Id = "2",
                            Code = new CodeableConcept("http://www.nlm.nih.gov/research/umls/rxnorm", "6809")
                        }
                    }
                }
            };
            using var librarySetInvoker = cqlToolkit.CreateLibrarySetInvoker();
            var result = librarySetInvoker.InvokeLibraryDefinition(
                FhirCqlContext.ForBundle(bundle), cqlLibraryString.LibraryIdentifier, "By category");
            var observations = ((IEnumerable<Observation>)result!).ToList();
            observations.Should().ContainSingle().Which.Id.Should().Be("1");
        }

        [TestMethod]
        public void Retrieve_TerminologyTheAnalyzerCannotEnumerate_PackagesWithoutACodeFilter()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                codesystem "RxNorm": 'http://www.nlm.nih.gov/research/umls/rxnorm'
                code "Metformin": '6809' from "RxNorm"
                code "Other": '1234' from "RxNorm"
                define "Codes": { "Metformin", "Other" }
                define "Observations": [Observation: "Codes"]
                """);
            var retrieve = (Retrieve)lib.statements.Single(s => s.name == "Observations").expression;
            retrieve.codeProperty.Should().Be("code");

            var requirements = new DataRequirementsAnalyzer(new LibrarySetWithDefinitions(new LibrarySet("Test", lib)), lib).Analyze();
            var observation = requirements.Should().ContainSingle(r => r.Type == FHIRAllTypes.Observation).Subject;
            observation.CodeFilter.Should().BeEmpty();
            observation.MustSupport.Should().Contain("code");
        }

        [TestMethod]
        public void Retrieve_ValueSet_PackagesWithACodeFilter()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'
                using FHIR version '4.0.1'
                valueset "Statins": 'http://fire.ly/ValueSet/Statins'
                define "Immunizations": [Immunization: "Statins"]
                """);

            var requirements = new DataRequirementsAnalyzer(new LibrarySetWithDefinitions(new LibrarySet("Test", lib)), lib).Analyze();
            var immunization = requirements.Should().ContainSingle(r => r.Type == FHIRAllTypes.Immunization).Subject;
            var codeFilter = immunization.CodeFilter.Should().ContainSingle().Subject;
            codeFilter.Path.Should().Be("vaccineCode");
            codeFilter.ValueSet.Should().Be("http://fire.ly/ValueSet/Statins");
            immunization.MustSupport.Should().Contain("vaccineCode");
        }
    }
}
