/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Abstractions;
using Hl7.Cql.CodeGeneration.NET.Toolkit.Internal;
using Hl7.Cql.Compiler;
using Hl7.Cql.Compiler.Preprocessing;
using Hl7.Cql.Elm;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Runtime;
using Hl7.Cql.Runtime.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoreTests
{
    [TestClass]
    public class LibraryPreprocessorTest
    {
        private static DirectoryInfo ElmDir => LibrarySetsDirs.Demo.ElmDir;

        private Library FHIRHelpers() =>
            Library.LoadFromJson(new FileInfo(Path.Combine(ElmDir.FullName, "FHIRHelpers.json")));

        [TestMethod]
        public void MATGlobal_Add_ResultTypeSpecifier()
        {
            var file = new FileInfo(Path.Combine(ElmDir.FullName, "MATGlobalCommonFunctionsFHIR4.json"));
            file.Exists.Should().BeTrue();

            var lib = Library.LoadFromJson(file);
            var rtsChecker = new ResultTypeSpecifierChecker();
            rtsChecker.Start(lib);
            // there are nodes missing resultTypeSpecifiers.
            rtsChecker.Nodes.Should().NotBeEmpty();

            var ls = new LibrarySet(FHIRHelpers(), lib);
            var pp = new LibraryPreprocessor(ls, NullLoggerFactory.Instance);
            pp.PreprocessLibrary(lib);
            rtsChecker = new ResultTypeSpecifierChecker();
            rtsChecker.Start(lib);
            // after pre-processing the library, there should be no such nodes remaining.
            rtsChecker.Nodes.Should().BeEmpty();
        }

        [TestMethod]
        [DataRow("2", DisplayName = "A constant exponent of zero or more")]
        [DataRow(null, DisplayName = "An exponent that is not a constant")]
        public void PowerOfIntegers_DeclaredAsInteger_KeepsItsIntegerResult(string? exponent)
        {
            var power = PowerOfIntegers(exponent is null ? IntegerRef("N") : IntegerLiteral(exponent), SystemTypes.IntegerType);

            Preprocess(power);

            power.resultTypeName.Should().Be(SystemTypes.IntegerType.name);
            power.operand.Should().NotContain(operand => operand is ToDecimal);
        }

        [TestMethod]
        public void PowerOfIntegers_WithNegativeLiteralExponent_BecomesADecimalPower()
        {
            var power = PowerOfIntegers(IntegerLiteral("-2"), SystemTypes.IntegerType);

            Preprocess(power);

            AssertDecimalPower(power);
        }

        [TestMethod]
        public void PowerOfIntegers_WithNegatedLiteralExponent_BecomesADecimalPower()
        {
            // The reference translator writes -2 as a Negate over the literal 2.
            var negate = new Negate { operand = IntegerLiteral("2") }.WithResultType(SystemTypes.IntegerType);
            var power = PowerOfIntegers(negate, SystemTypes.IntegerType);

            Preprocess(power);

            AssertDecimalPower(power);
        }

        [TestMethod]
        public void PowerOfIntegers_WithNegatedZeroExponent_KeepsItsIntegerResult()
        {
            var negate = new Negate { operand = IntegerLiteral("0") }.WithResultType(SystemTypes.IntegerType);
            var power = PowerOfIntegers(negate, SystemTypes.IntegerType);

            Preprocess(power);

            power.resultTypeName.Should().Be(SystemTypes.IntegerType.name);
            power.operand.Should().NotContain(operand => operand is ToDecimal);
        }

        [TestMethod]
        public void PowerOfIntegers_DeclaredAsDecimal_BecomesADecimalPower()
        {
            var power = PowerOfIntegers(IntegerRef("N"), SystemTypes.DecimalType);

            Preprocess(power);

            AssertDecimalPower(power);
        }

        private static ExpressionRef IntegerRef(string name) =>
            new ExpressionRef { name = name }.WithResultType(SystemTypes.IntegerType);

        private static Power PowerOfIntegers(Expression exponent, NamedTypeSpecifier resultType) =>
            new Power { locator = "1:1-1:16", operand = [IntegerLiteral("10"), exponent] }.WithResultType(resultType);

        private static void Preprocess(Power power)
        {
            var lib = new Library
            {
                identifier = new VersionedIdentifier { id = "PowerTest", version = "1.0.0" },
                schemaIdentifier = new VersionedIdentifier { id = "urn:hl7-org:elm", version = "r1" },
                statements =
                [
                    new ExpressionDef { name = "N", context = "Patient", expression = IntegerLiteral("3") }.WithResultType(SystemTypes.IntegerType),
                    new ExpressionDef { name = "PowExpr", context = "Patient", expression = power }.WithResultType(power.resultTypeSpecifier),
                ]
            };

            new LibraryPreprocessor(new LibrarySet(lib), NullLoggerFactory.Instance).PreprocessLibrary(lib);
        }

        private static void AssertDecimalPower(Power power)
        {
            power.resultTypeSpecifier.Should().BeEquivalentTo(SystemTypes.DecimalType);
            power.resultTypeName.Should().Be(SystemTypes.DecimalType.name);
            power.operand.Should().AllSatisfy(operand =>
            {
                operand.Should().BeOfType<ToDecimal>();
                operand.resultTypeName.Should().Be(SystemTypes.DecimalType.name);
            });
        }

        [TestMethod]
        public void ImplicitListQuery_ReturnClause_GetsListElementType()
        {
            // The Java translator types the Query it synthesizes for list traversal over a property
            // (source alias `$this`, `return all ...`) as a list, but leaves its ReturnClause untyped.
            var lib = Library.LoadFromJson(new FileInfo(Path.Combine(ElmDir.FullName, "ColorectalCancerScreeningsFHIR.json")));
            var queries = new List<Query>();
            new ElmTreeWalker(node =>
            {
                if (node is Query { resultTypeSpecifier: ListTypeSpecifier, @return.resultTypeSpecifier: null } query)
                    queries.Add(query);
                return false;
            }).Start(lib);
            queries.Should().NotBeEmpty();

            new MissingResultTypeSpecifierCorrector(NullLogger<MissingResultTypeSpecifierCorrector>.Instance).Fix(lib);

            queries.Should().AllSatisfy(query =>
                query.@return.resultTypeSpecifier.Should().BeSameAs(((ListTypeSpecifier)query.resultTypeSpecifier).elementType));
        }

        [TestMethod]
        public void ImplicitMultiSourceTupleReturn_TupleAndElements_GetTypes()
        {
            // For a multi-source query without a return clause, the Java translator synthesizes
            // `return Tuple { alias: alias, ... }` and leaves both the Tuple and its element values untyped.
            var lib = LoadDqm("CMS951FHIRKidneyHealthEval");
            var tuples = new List<(Hl7.Cql.Elm.Tuple tuple, TupleTypeSpecifier type)>();
            new ElmTreeWalker(node =>
            {
                if (node is Query { resultTypeSpecifier: ListTypeSpecifier { elementType: TupleTypeSpecifier type }, @return.expression: Hl7.Cql.Elm.Tuple { resultTypeSpecifier: null } tuple }
                    && tuple.element.All(e => e.value.resultTypeSpecifier is null))
                    tuples.Add((tuple, type));
                return false;
            }).Start(lib);
            tuples.Should().NotBeEmpty();

            new MissingResultTypeSpecifierCorrector(NullLogger<MissingResultTypeSpecifierCorrector>.Instance).Fix(lib);

            tuples.Should().AllSatisfy(t =>
            {
                t.tuple.resultTypeSpecifier.Should().BeSameAs(t.type);
                t.tuple.element.Select(e => e.value.resultTypeSpecifier)
                    .Should().Equal(t.type.element.Select(e => e.elementType));
            });
        }

        [TestMethod]
        public void CallToNonOverloadedFunction_GetsSignature()
        {
            // With its default signature level, the Java translator emits an empty signature on calls to a
            // function that has no overloads, such as most FHIRHelpers 4.4 conversions.
            var fhirHelpers = LoadDqm("FHIRHelpers");
            var lib = LoadDqm("QICoreCommon");
            var refs = new List<FunctionRef>();
            new ElmTreeWalker(node =>
            {
                if (node is FunctionRef { libraryName: "FHIRHelpers", signature: null, operand.Length: > 0 } functionRef)
                    refs.Add(functionRef);
                return false;
            }).Start(lib);
            refs.Should().NotBeEmpty();

            var ls = new LibrarySet(fhirHelpers, lib);
            new ExpressionRefCorrector(NullLogger<ExpressionRefCorrector>.Instance, ls).Fix(lib);

            refs.Should().AllSatisfy(r => r.signature.Should().HaveSameCount(r.operand));
        }

        [TestMethod]
        public void ProfiledBoundElementValue_IsTypedAsString()
        {
            // Through QICore, the Java translator gives `periodUnit.value` the type of the binding (UnitsOfTime)
            // and leaves `periodUnit` itself untyped; through plain FHIR it types them String and UnitsOfTime.
            var lib = LoadDqm("CumulativeMedicationDuration");
            var props = new List<Property>();
            new ElmTreeWalker(node =>
            {
                if (node is Property { path: "value", source: Property { path: "periodUnit" } } valueProp)
                    props.Add(valueProp);
                return false;
            }).Start(lib);
            props.Should().NotBeEmpty();
            props.Should().AllSatisfy(p => p.resultTypeName.Name.Should().Be("{http://hl7.org/fhir}UnitsOfTime"));

            new ProfiledValueSetPropertyCorrector(NullLogger<ProfiledValueSetPropertyCorrector>.Instance).Fix(lib);

            props.Should().AllSatisfy(p =>
            {
                p.resultTypeName.Should().Be(SystemTypes.StringType.name);
                ((Property)p.source).resultTypeName.Name.Should().Be("{http://hl7.org/fhir}UnitsOfTime");
            });
        }

        [TestMethod]
        public void DuplicateExpressionDefs_SurvivePreprocessing_AndFailWhenCompiled()
        {
            // Hand-edited ELM that defines the same expression twice. Preprocessing keeps both definitions;
            // adding the second one to the library's definitions then fails.
            var lib = new Library
            {
                identifier = new VersionedIdentifier { id = "DuplicateExpressionTest", version = "1.0.0" },
                schemaIdentifier = new VersionedIdentifier { id = "urn:hl7-org:elm", version = "r1" },
                statements =
                [
                    IntegerExpressionDef("Dup", IntegerLiteral("1")),
                    IntegerExpressionDef("Dup", IntegerLiteral("2")),
                    IntegerExpressionDef("UsesDup", new ExpressionRef
                    {
                        name = "Dup",
                        resultTypeSpecifier = SystemTypes.IntegerType,
                        resultTypeName = SystemTypes.IntegerType.name
                    })
                ]
            };

            new LibraryPreprocessor(new LibrarySet(lib), NullLoggerFactory.Instance).PreprocessLibrary(lib);
            lib.statements.Where(s => s.name == "Dup").Should().HaveCount(2);

            var build = () => BuildLibrary(lib);
            var exception = build.Should().Throw<CqlException<ExpressionBuildingError>>().Which;
            ExceptionChain(exception).OfType<ArgumentException>()
                .Should().ContainSingle().Which.Message.Should().Contain("Overload already exists");
        }

        [TestMethod]
        public void IdenticalDuplicateFunctionDefs_AmongOtherOverloads_CollapseAndTheCallCompiles()
        {
            // Hand-edited ELM that defines F(Integer) twice, with the same body, next to an F(String) overload.
            var lib = DuplicateFunctionLibrary();
            var firstFInteger = lib.statements.OfType<FunctionDef>().ElementAt(1);

            new LibraryPreprocessor(new LibrarySet(lib), NullLoggerFactory.Instance).PreprocessLibrary(lib);

            lib.statements.OfType<FunctionDef>().Should().HaveCount(2).And.Contain(firstFInteger);
            var build = () => BuildLibrary(DuplicateFunctionLibrary());
            build.Should().NotThrow();
        }

        [TestMethod]
        public void DuplicateFunctionDefs_WithDifferentBodies_FailPreprocessing()
        {
            var lib = DuplicateFunctionLibrary(secondFIntegerBody: "1");
            var functions = lib.statements.OfType<FunctionDef>().ToArray();

            var preprocess = () => new LibraryPreprocessor(new LibrarySet(lib), NullLoggerFactory.Instance).PreprocessLibrary(lib);

            var error = preprocess.Should().Throw<CqlException<LibraryHasConflictingOverloads>>().Which.Error;
            error.First.Should().BeSameAs(functions[1]);
            error.Second.Should().BeSameAs(functions[2]);
        }

        private static Library DuplicateFunctionLibrary(string secondFIntegerBody = "0") => new()
        {
            identifier = new VersionedIdentifier { id = "DuplicateFunctionTest", version = "1.0.0" },
            schemaIdentifier = new VersionedIdentifier { id = "urn:hl7-org:elm", version = "r1" },
            statements =
            [
                IntegerFunctionDef("F", SystemTypes.StringType),
                IntegerFunctionDef("F", SystemTypes.IntegerType),
                IntegerFunctionDef("F", SystemTypes.IntegerType, secondFIntegerBody),
                IntegerExpressionDef("CallsF", new FunctionRef
                {
                    name = "F",
                    signature = [SystemTypes.IntegerType],
                    operand = [IntegerLiteral("1")]
                })
            ]
        };

        private static CqlDefinitionDictionary BuildLibrary(Library lib)
        {
            using var serviceProvider = ElmToolkitServices.AddCqlCompilerServices(new ServiceCollection().AddDebugLogging()).BuildServiceProvider(validateScopes: true);
            using var servicesScope = serviceProvider.CreateScope();
            return servicesScope.ServiceProvider.GetRequiredService<LibraryCodeBuilder>().ProcessLibrary(lib);
        }

        private static IEnumerable<Exception> ExceptionChain(Exception? e)
        {
            for (; e is not null; e = e.InnerException)
                yield return e;
        }

        private static Literal IntegerLiteral(string value) => new()
        {
            value = value,
            valueType = SystemTypes.IntegerType.name,
            resultTypeSpecifier = SystemTypes.IntegerType,
            resultTypeName = SystemTypes.IntegerType.name
        };

        private static ExpressionDef IntegerExpressionDef(string name, Expression expression) => new()
        {
            name = name,
            context = "Patient",
            expression = expression,
            resultTypeSpecifier = SystemTypes.IntegerType,
            resultTypeName = SystemTypes.IntegerType.name
        };

        private static FunctionDef IntegerFunctionDef(string name, NamedTypeSpecifier operandType, string body = "0") => new()
        {
            name = name,
            context = "Patient",
            operand = [new OperandDef { name = "x", operandTypeSpecifier = operandType, operandType = operandType.name }],
            expression = IntegerLiteral(body),
            resultTypeSpecifier = SystemTypes.IntegerType,
            resultTypeName = SystemTypes.IntegerType.name
        };

        private static Library LoadDqm(string name) =>
            Library.LoadFromJson(new FileInfo(Path.Combine(LibrarySetsDirs.DqmQiCore2025.ElmDir.FullName, name + ".json")));

        // CqlOperatorsBinder's Coalesce coverage now lives in CqlOperatorsBinderTests.cs.
        // TestTypeResolver stays here because those tests still use it from the same project.
    }

    internal class TestTypeResolver : BaseTypeResolver
    {
        internal override PatientTypeInfo CreatePatientTypeInfo() =>
            new PatientTypeInfo(
                resolveType: () => typeof(object),
                resolveBirthDateGetter: _ => null);

        internal override IEnumerable<Assembly> ModelAssemblies => [];

        internal override IEnumerable<string> ModelNamespaces => [];

        internal override PropertyInfo GetPrimaryCodePath(string typeSpecifier) => throw new NotImplementedException();

        internal override bool ShouldUseSourceObject(Type type, string propertyName) => false;
    }

    class ResultTypeSpecifierChecker : BaseElmTreeWalker
    {
        internal List<object> Nodes = new();

        protected override bool Process(object node)
        {
            if (node switch
            {
                FunctionRef fr => fr.resultTypeSpecifier is null,
                ExpressionRef er => er.resultTypeSpecifier is null,
                _ => false
            })
            {
                Nodes.Add(node);
            }
            return false;
        }

    }
}
