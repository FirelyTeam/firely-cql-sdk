/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CodeGeneration.NET;
using Hl7.Cql.Compiler;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.CqlToElm.Test
{
    [TestClass]
    public class FunctionDefinitionTest : Base
    {
        private FunctionDef shouldDefineFunction(Library l, string name) =>
            l.ShouldDefine<FunctionDef>(name);

        [TestMethod]
        public void DefinePrivateFluentFunction()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                                                     library FuncTest version '1.0.0'
                                                     using FHIR version '4.0.1'
                                                     context Patient
                                                     define private fluent function Two(): 2
                                                     """);
            var f = shouldDefineFunction(library, "Two");
            f.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            f.expression.Should().BeLiteralInteger(2);
            f.fluent.Should().BeTrue();
            f.accessLevel.Should().Be(AccessModifier.Private);
            f.context.Should().Be("Patient");
        }

        [TestMethod]
        public void DefinePublicNonFluentExternalFunction()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                                                     library FuncTest version '1.0.0'
                                                     define public function Ext() returns String: external
                                                     """);
            var f = shouldDefineFunction(library, "Ext");
            f.resultTypeSpecifier.Should().Be(SystemTypes.StringType);
            f.expression.Should().BeNull();
            f.fluent.Should().BeFalse();
            f.accessLevel.Should().Be(AccessModifier.Public);
        }

        [TestMethod]
        public void UntypedFunctionsAreIllegal()
        {
            _ = CreateCqlToolkit().MakeLibrary("""
                                           library FuncTest version '1.0.0'
                                           define public function Ext(): external
                                           """,
                                           "External functions must specify a return type.");
        }


        [TestMethod]
        public void RedefinitionWithTheSameSignatureIsAnError()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                                                     library FuncTest version '1.0.0'
                                                     define function Twice(x Integer): x * 2
                                                     define function Twice(x Integer): x + x
                                                     """,
                                                     "A function named Twice with the same type of arguments is already defined in this library.");

            // The first definition stands; the second is not added.
            library.statements.OfType<FunctionDef>().Where(f => f.name == "Twice").Should().ContainSingle();
        }

        private static Library Translate(string cql)
        {
            var source = CqlLibraryString.Parse(cql);
            return CreateCqlToolkit().AddCqlLibraries([source]).TranslateToElm().ArtifactsById[source].ResultElmLibrary!;
        }

        [DataTestMethod]
        [DataRow("Procedure", "AllergyIntolerance")]
        [DataRow("Integer", "AllergyIntolerance")] // no clash: Integer and Any
        [DataRow("Any", "AllergyIntolerance")]
        public void Overloads_That_Clash_Only_Because_An_Operand_Type_Is_Unresolved_Report_The_Operand_Types(string first, string second)
        {
            // Without the model, Procedure and AllergyIntolerance fall back to Any, so the overloads can have the same
            // operand types; that is a consequence of the unresolved types, which are what is reported.
            var library = Translate($"""
                library FuncTest version '1.0.0'
                using Unknown version '1.0.0'
                define function f(x {first}): 1
                define function f(x {second}): 2
                """);

            var errors = library.GetErrors();
            errors.Select(e => e.message).Should().NotContain(m => m.Contains("already defined"));
            errors.Select(e => e.message).Should().Contain("Model Unknown version 1.0.0 is not available.");
            var unresolved = new[] { first, second }.Count(t => t is not ("Integer" or "Any"));
            errors.Where(e => e.message == "A named type is required in this context.").Should().HaveCount(unresolved)
                  .And.OnlyContain(e => e.HasPosition());
        }

        [TestMethod]
        public void A_Later_Overload_That_Clashes_With_An_Unresolved_One_Is_Reported()
        {
            // The first overload's operand type falls back to Any; the second, written as Any, is left out and says so.
            var library = Translate("""
                library FuncTest version '1.0.0'
                using Unknown version '1.0.0'
                define function f(x AllergyIntolerance): 1
                define function f(x Any): 2
                """);

            var messages = library.GetErrors().Select(e => e.message).ToArray();
            messages.Should().Contain("A function named f with the same type of arguments is already defined in this library.");
            messages.Should().Contain("A named type is required in this context.");
        }

        [TestMethod]
        public void A_Function_Whose_Name_Is_Taken_By_An_Expression_Reports_Its_Operand_Types_Too()
        {
            var library = Translate("""
                library FuncTest version '1.0.0'
                using Unknown version '1.0.0'
                define f: 1
                define function f(x Procedure): 2
                """);

            var messages = library.GetErrors().Select(e => e.message).ToArray();
            messages.Should().Contain("Identifier f is already in use in this library.");
            messages.Should().Contain("A named type is required in this context.");
        }

        [TestMethod]
        public void Overloads_That_Cannot_Be_Combined_Are_Named_With_Their_Operand_Types()
        {
            var f1 = new FunctionDef { name = "f", operand = [new OperandDef { name = "x", operandTypeSpecifier = SystemTypes.IntegerType }] };
            var f2 = new FunctionDef { name = "f", operand = [new OperandDef { name = "y", operandTypeSpecifier = SystemTypes.IntegerType }] };

            var create = () => OverloadedFunctionDef.Create(f1, f2);

            create.Should().Throw<ArgumentException>().WithMessage($"*'f({SystemTypes.IntegerType})', 'f({SystemTypes.IntegerType})'*");
        }

        [TestMethod]
        public void An_Unresolved_Operand_Type_Does_Not_Hide_A_Redefinition_Of_Another_Overload()
        {
            var library = Translate("""
                library FuncTest version '1.0.0'
                using Unknown version '1.0.0'
                define function f(x Procedure): 1
                define function f(x Integer): 2
                define function f(x Integer): 3
                """);

            library.GetErrors().Select(e => e.message).Should()
                   .Contain("A function named f with the same type of arguments is already defined in this library.");
        }

        [DataTestMethod]
        [DataRow("Unknown", "x Procedure")]
        [DataRow("FHIR", "x Patient, y Foo")]
        public void Overloads_With_An_Unresolved_Operand_Type_Written_The_Same_Are_A_Redefinition(string model, string operands)
        {
            var library = Translate($"""
                library FuncTest version '1.0.0'
                using {model} version '{(model == "FHIR" ? "4.0.1" : "1.0.0")}'
                define function f({operands}): 1
                define function f({operands}): 1
                """);

            var errors = library.GetErrors();
            errors.Where(e => e.message == "A function named f with the same type of arguments is already defined in this library.")
                  .Should().ContainSingle().Which.startLine.Should().Be(4);
            library.statements.OfType<FunctionDef>().Where(f => f.name == "f").Should().ContainSingle();
        }

        [TestMethod]
        public void OverloadWithADifferentSignatureIsAllowed()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                                                     library FuncTest version '1.0.0'
                                                     define function Twice(x Integer): x * 2
                                                     define function Twice(x Decimal): x * 2.0
                                                     """);

            library.statements.OfType<FunctionDef>().Where(f => f.name == "Twice").Should().HaveCount(2);
        }

        [TestMethod]
        public void FunctionNamedLikeAnExpressionIsAnError()
        {
            _ = CreateCqlToolkit().MakeLibrary("""
                                           library FuncTest version '1.0.0'
                                           define Twice: 2
                                           define function Twice(x Integer): x * 2
                                           """,
                                           "Identifier Twice is already in use in this library.");
        }

        [TestMethod]
        public void OptionalReturnTypesMayBeTheSame()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library FuncTest version '1.0.0'
                define function Two() returns Integer: 2
                """);

            var f = shouldDefineFunction(library, "Two");
            f.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
        }

        [TestMethod]
        public void OptionalReturnTypesMayBeSupertype()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library FuncTest version '1.0.0'
                define function Two() returns Any: 2
                """);

            var f = shouldDefineFunction(library, "Two");
            f.resultTypeSpecifier.Should().Be(SystemTypes.AnyType);
        }

        [TestMethod]
        public void MakesParametersVisibleInScope()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                                                     library FuncTest version '1.0.0'
                                                     define function Double(a Integer): a*2
                                                     """);

            var f = shouldDefineFunction(library, "Double");
            f.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            var mul = f.expression.Should().BeOfType<Multiply>().Subject;
            mul.operand[0].Should().BeOfType<OperandRef>().Which.name.Should().Be("a");
        }

        [TestMethod]
        public void SignalsUnknownParameters()
        {
            CreateCqlToolkit().MakeLibrary("""
                                       library FuncTest version '1.0.0'
                                       define function Double(a Integer): b
                                       """,
                                       "Could not resolve identifier b in the current library.");
        }

        [TestMethod]
        public void ResolvesInParentScope()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                                                     library FuncTest version '1.0.0'
                                                     define b: 5
                                                     define function Double(a Integer): b
                                                     """);

            var f = shouldDefineFunction(library, "Double");
            f.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            var expr = f.expression.Should().BeOfType<ExpressionRef>().Subject;
            expr.name.Should().Be("b");
            expr.libraryName.Should().BeNull();
        }

        [TestMethod]
        public void ResolvesNearestScope()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                                                     library FuncTest version '1.0.0'
                                                     define a: 5
                                                     define function Replace(a String): a
                                                     """);

            var f = shouldDefineFunction(library, "Replace");
            f.resultTypeSpecifier.Should().Be(SystemTypes.StringType);
            f.expression.Should().BeOfType<OperandRef>().Which.name.Should().Be("a");
        }

        [TestMethod]
        public void DoesForwardsReference()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                                                     library FuncTest version '1.0.0'
                                                     define b: a
                                                     define a: 5
                                                     """);

            var f = library.ShouldDefine<ExpressionDef>("b");
            f.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType);
            f.expression.Should().BeOfType<ExpressionRef>().Which.name.Should().Be("a");
        }

        [TestMethod]
        public void DetectsCycle()
        {
            _ = CreateCqlToolkit().MakeLibrary("""
                                           library FuncTest version '1.0.0'
                                           define a: b
                                           define b: a
                                           """,
                                           "Cannot resolve reference to expression or function a because it results in a circular reference.");
        }

        // The error names the definition that is referenced, here the first one of the cycle, translated first.
        [TestMethod]
        public void DetectsCycle_NamesTheDefinitionReferenced()
        {
            _ = CreateCqlToolkit().MakeLibrary("""
                                           library FuncTest version '1.0.0'
                                           define "First": "Second"
                                           define "Second": "First"
                                           """,
                                           "Cannot resolve reference to expression or function First because it results in a circular reference.");
        }

        [TestMethod]
        public void CallsFluentOnMember()
        {
            var lib = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                                                 library FuncTest version '1.0.0'

                                                 using FHIR version '4.0.1'
                                                 include FHIRHelpers version '4.0.1'

                                                 define fluent function "To date interval"(period FHIR.Period):
                                                     Interval[date from start of period, date from end of period]

                                                 define fluent function "Interval"(coverage FHIR.Coverage):
                                                     (coverage.period as FHIR.Period)."To date interval"()

                                                 """);
            lib.GetErrors().Should().BeEmpty();
        }

        [TestMethod]
        public void CallsFluentOnMember_AcrossLibrary()
        {
            var cqlToolkit = CreateCqlToolkit().AddFHIRHelpers();
            var fluentLib = cqlToolkit.MakeLibrary("""
                                                         library FluentLib version '1.0.0'

                                                         using FHIR version '4.0.1'
                                                         include FHIRHelpers version '4.0.1'

                                                         define fluent function "To date interval"(period FHIR.Period):
                                                             Interval[date from start of period, date from end of period]
                                                         """);

            var testLib = cqlToolkit.MakeLibrary("""
                                                library FuncTest version '1.0.0'

                                                using FHIR version '4.0.1'

                                                include FluentLib version '1.0.0'
                                                include FHIRHelpers version '4.0.1'

                                                define fluent function "Interval"(coverage FHIR.Coverage):
                                                    (coverage.period as FHIR.Period)."To date interval"()
                                                """);
            testLib.GetErrors().Should().BeEmpty();
            testLib.statements.Should().NotBeNull();
            testLib.statements.Should().HaveCount(1);
            var subject = testLib.statements[0].Should().BeOfType<FunctionDef>().Subject;
        }

        [TestMethod]
        public void BirthdatePlusAge()
        {
            var cqlToolkit = CreateCqlToolkit().AddFHIRHelpers();;
            var lib = cqlToolkit.MakeLibrary("""
                                         library Test version '1.0.0'

                                         using FHIR version '4.0.1'

                                         include FHIRHelpers version '4.0.1'

                                         define function f(patient FHIR.Patient, condition FHIR.Condition):
                                           patient.birthDate + (condition.onset as FHIR.Age)
                                         """);
            var add = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Add>();
            add.operand.Should().HaveCount(2);
            var toDate = add.operand[0].Should().BeOfType<FunctionRef>().Subject;
            Assert.AreEqual("FHIRHelpers", toDate.libraryName);
            Assert.AreEqual("ToDate", toDate.name);
            Assert.AreEqual(1, toDate.operand?.Length);
            Assert.AreEqual(SystemTypes.DateType, toDate.resultTypeSpecifier);
            var toQuantity = add.operand[1].Should().BeOfType<FunctionRef>().Subject;
            Assert.AreEqual("FHIRHelpers", toQuantity.libraryName);
            Assert.AreEqual("ToQuantity", toQuantity.name);
            Assert.AreEqual(1, toQuantity.operand?.Length);
            Assert.AreEqual(SystemTypes.QuantityType, toQuantity.resultTypeSpecifier);
        }

        [TestMethod]
        public void ComplexCaseStatement()
        {
            var lib = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                                                 library FuncTest version '1.0.0'

                                                 using FHIR version '4.0.1'
                                                 include FHIRHelpers version '4.0.1'

                                                 define fluent function "Onset date"(condition FHIR.Condition, birthDate Date):
                                                 case
                                                     when condition is null or condition.onset is null then
                                                         null
                                                     when condition.onset is FHIR.dateTime then
                                                         date from (condition.onset as FHIR.dateTime)
                                                     when condition.onset is FHIR.Period then
                                                         date from start of (condition.onset as FHIR.Period)
                                                     when condition.onset is FHIR.Age and birthDate is not null then
                                                         birthDate + (condition.onset as FHIR.Age)
                                                     when condition.onset is Range and birthDate is not null then
                                                         birthDate + (condition.onset as FHIR.Range).low
                                                     else
                                                         null
                                                 end
                                                 """);
            var cs = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Case>();
            cs.Should().HaveType(SystemTypes.DateType);
        }

        [TestMethod]
        public void External_Function()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library FuncTest version '1.0.0'

                define function Add(left Integer, right Integer) returns Integer: external
                """);
            lib.statements.Should().HaveCount(1);
            var fd = lib.statements[0].Should().BeOfType<FunctionDef>().Subject;
            fd.external.Should().BeTrue();
            fd.externalSpecified.Should().BeTrue();
            fd.expression.Should().BeNull();
        }

        [TestMethod]
        public void CSharp_Keyword_Parameter_Name()
        {
            var cqlToolkit = CreateCqlToolkit();
            var cqlLibraryString = CqlLibraryString.Parse(
                """
                library FuncTest version '1.0.0'

                define function ToInteger(decimal System.Decimal) returns System.Integer: external
                """);

            var lib = cqlToolkit.MakeLibrary(cqlLibraryString.Cql);
            var irDefinitionDictionary = cqlToolkit.CreateElmToolkit().ProcessLibrary(lib);
            // Unlike the old CqlLambdaDefinition, the IR lambda does not carry a leading
            // CqlContext parameter (see CqlLambdaDefinition remarks) -- so its Parameters list is
            // CQL-operand-only and the index shifts down by one. The registered
            // DefinitionSignature, however, is a documented parity quirk for EXTERNAL functions
            // specifically (see CodeBuilderContext.LibraryDefs.cs's HandleExternalFunction
            // NOTE): it still carries a synthetic leading typeof(CqlContext) entry, faithfully
            // replicating the old builder's signature for this lookup.
            var cqlDefinition = irDefinitionDictionary["FuncTest-1.0.0", new DefinitionSignature("ToInteger", typeof(CqlContext), typeof(decimal?))] is CqlLambdaDefinition ld ? ld.Lambda : null;
            cqlDefinition.Should().NotBeNull();
            cqlDefinition!.Parameters.Should().HaveCount(1);
            cqlDefinition.Parameters[0].NameHint.Should().Be("decimal");

            var act = () =>
            {
                using var librarySetInvoker = cqlToolkit.CreateLibrarySetInvoker();
                _ = librarySetInvoker;
            };
            act.Should().NotThrow();
        }

        /// <summary>
        /// A library's own function over a concrete interval type ties with a System function over <c>Interval&lt;T&gt;</c>,
        /// once T is inferred, and is the one called.
        /// </summary>
        [DataTestMethod]
        [DataRow("Size", "Interval<Integer>", "Interval[1, 3]")]
        [DataRow("Size", "Interval<Date>", "Interval[@2020-01-01, @2020-02-01]")]
        [DataRow("Width", "Interval<Integer>", "Interval[1, 3]")]
        public void LibraryFunctionTakesPrecedenceOverATiedSystemFunction(string name, string operandType, string argument)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                                                      library FuncTest version '1.0.0'
                                                      define function {name}(I {operandType}): 42
                                                      define Result: {name}({argument})
                                                      """);

            library.ShouldDefine<ExpressionDef>("Result").expression
                .Should().BeOfType<FunctionRef>().Which.name.Should().Be(name);
            Evaluate(library, "Result").Should().Be(42);
        }

        private static object? Evaluate(Library library, string definition)
        {
            var elmToolkit = CreateElmToolkit();
            var definitions = elmToolkit.ProcessLibrary(library);
            LibrarySet librarySet = new("FuncTest", library);
            var generated = elmToolkit
                .GetLibrarySetCSharpCodeGenerator()
                .GenerateEachLibraryToCSharp(librarySet, definitions)
                .ToList();
            var compiled = elmToolkit
                .GetAssemblyCompiler()
                .CompileEachLibraryToAssemblies(generated, librarySet, elmToolkit.Config.DebugSymbolsFormat)
                .ToList();

            using var invoker = new InvocationToolkit()
                .AddAssemblyBinaries(AssemblyBinary.Default with { AssemblyBytes = compiled.Single().assemblyBinaryWithSourceCode.AssemblyBytes })
                .CreateLibrarySetInvoker();
            return invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(), library.VersionedLibraryIdentifier, definition);
        }
    }
}
