/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Invocation.Toolkit;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// A function or expression definition that reaches itself through its references is an error, reported on the reference
    /// that closes the cycle and on a reference to the cycle from outside it. Overloads are different functions. Each error
    /// is written as <c>line:column name</c>, where the library starts on line 1 and its definitions on line 2.
    /// </summary>
    [TestClass]
    public class CircularDefinitionTest : Base
    {
        // With or without a declared return type, wherever the call is in the body.
        [DataTestMethod]
        [DataRow("define function f(i Integer): f(i)",
            new[] { "2:31 f" }, DisplayName = "whole body")]
        [DataRow("define function f(i Integer): if i <= 1 then 1 else i * f(i - 1)",
            new[] { "2:57 f" }, DisplayName = "in an operator")]
        [DataRow("define function f(i Integer): if i <= 1 then f(i - 1) else 1",
            new[] { "2:46 f" }, DisplayName = "then branch")]
        [DataRow("define function f(i Integer): { f(i) }",
            new[] { "2:33 f" }, DisplayName = "in a list")]
        [DataRow("define function f(i Integer): (f(i)) as Integer",
            new[] { "2:32 f" }, DisplayName = "cast")]
        [DataRow("define function f(): f()",
            new[] { "2:22 f" }, DisplayName = "no operands")]
        [DataRow("define private function f(i Integer): f(i)",
            new[] { "2:39 f" }, DisplayName = "private")]
        [DataRow("define function f(i List<Integer>): f(i)",
            new[] { "2:37 f" }, DisplayName = "list operand")]
        [DataRow("define function f(i Integer): f(null)",
            new[] { "2:31 f" }, DisplayName = "null argument")]
        [DataRow("define function f(i Integer): (({ i }) X return f(X))",
            new[] { "2:49 f" }, DisplayName = "in a query")]
        [DataRow("define function f(i Integer) returns Tuple { a Integer }: Tuple { a: Abs(f(i).a) }",
            new[] { "2:74 f" }, DisplayName = "as the source of a member")]
        [DataRow("define function f(i Integer): f(i).value.unit",
            new[] { "2:31 f" }, DisplayName = "as the source of a member, without a type")]
        [DataRow("define function f(i Integer) returns Integer: f(i)",
            new[] { "2:47 f" }, DisplayName = "returns, whole body")]
        [DataRow("define function f(i Integer) returns Integer: if i <= 1 then 1 else i * f(i - 1)",
            new[] { "2:73 f" }, DisplayName = "returns, in an operator")]
        [DataRow("define function f(i Integer) returns String: f(i)",
            new[] { "2:46 f" }, DisplayName = "returns another type")]
        [DataRow("define function f(d Decimal): f(1)",
            new[] { "2:31 f" }, DisplayName = "through a conversion")]
        [DataRow("define function Abs(i Integer): Abs(i)",
            new[] { "2:33 Abs" }, DisplayName = "named as a System operator")]
        public void AFunctionThatCallsItself_IsReportedOnTheCall(string definitions, string[] errors) =>
            ShouldReportCycles(definitions, errors);

        // Every one of the calls has to go, so each has the error.
        [DataTestMethod]
        [DataRow("define function f(i Integer): f(f(i))",
            new[] { "2:31 f", "2:33 f" }, DisplayName = "nested")]
        [DataRow("define function f(i Integer) returns Integer: if i <= 1 then i else f(i - 1) + f(i - 2)",
            new[] { "2:69 f", "2:80 f" }, DisplayName = "two calls")]
        public void EachCallThatClosesACycle_IsReported(string definitions, string[] errors) =>
            ShouldReportCycles(definitions, errors);

        // The function translated first is the one the error names.
        [DataTestMethod]
        [DataRow("define function f(i Integer): g(i)\ndefine function g(i Integer): f(i)",
            new[] { "3:31 f" }, DisplayName = "f first")]
        [DataRow("define function g(i Integer): f(i)\ndefine function f(i Integer): g(i)",
            new[] { "3:31 g" }, DisplayName = "g first")]
        [DataRow("define function f(i Integer) returns Integer: g(i)\ndefine function g(i Integer) returns Integer: f(i)",
            new[] { "3:47 f" }, DisplayName = "both return")]
        [DataRow("define function f(i Integer) returns Integer: g(i)\ndefine function g(i Integer): f(i)",
            new[] { "3:31 f" }, DisplayName = "f returns")]
        [DataRow("define function f(i Integer): g(i)\ndefine function g(i Integer) returns Integer: f(i)",
            new[] { "3:47 f" }, DisplayName = "g returns")]
        [DataRow("define function f(i Integer): g(i)\ndefine function g(i Integer): h(i)\ndefine function h(i Integer): f(i)",
            new[] { "4:31 f" }, DisplayName = "three functions")]
        [DataRow("define function isEven(i Integer) returns Boolean: if i = 0 then true else isOdd(i - 1)\ndefine function isOdd(i Integer) returns Boolean: if i = 0 then false else isEven(i - 1)",
            new[] { "3:76 isEven" }, DisplayName = "isEven and isOdd")]
        public void FunctionsThatCallEachOther_AreReportedOnceOnTheCallThatClosesTheCycle(string definitions, string[] errors) =>
            ShouldReportCycles(definitions, errors);

        [DataTestMethod]
        [DataRow("define function f(i Integer): f(ToString(i))\ndefine function f(s String): f(1)",
            new[] { "3:30 f(Integer)" }, DisplayName = "Integer first")]
        [DataRow("define function f(s String): f(1)\ndefine function f(i Integer): f(ToString(i))",
            new[] { "3:31 f(String)" }, DisplayName = "String first")]
        [DataRow("define function f(i Integer) returns String: f(ToString(i))\ndefine function f(s String) returns String: f(1)",
            new[] { "3:45 f(Integer)" }, DisplayName = "both return")]
        [DataRow("define function f(i Integer, l List<String>): f(i, l)\ndefine function f(i Integer): i",
            new[] { "2:47 f(Integer, List<String>)" }, DisplayName = "two operands")]
        public void OverloadsInACycle_AreNamedWithTheirOperandTypes(string definitions, string[] errors) =>
            ShouldReportCycles(definitions, errors);

        [DataTestMethod]
        [DataRow("define fluent function f(i Integer): i.f()",
            new[] { "2:40 f" }, DisplayName = "itself")]
        [DataRow("define fluent function f(i Integer) returns Integer: if i <= 1 then 1 else i * (i - 1).f()",
            new[] { "2:88 f" }, DisplayName = "itself, returns")]
        [DataRow("define fluent function f(i Integer): i.g()\ndefine fluent function g(i Integer): i.f()",
            new[] { "3:40 f" }, DisplayName = "each other")]
        public void FluentFunctionsInACycle_AreReported(string definitions, string[] errors) =>
            ShouldReportCycles(definitions, errors);

        // One error on each reference that leads into the cycle. Y references X, which has the error, and gets none.
        [DataTestMethod]
        [DataRow("define function f(i Integer): f(i)\ndefine X: f(1)",
            new[] { "2:31 f", "3:11 f" }, DisplayName = "after the function")]
        [DataRow("define X: f(1)\ndefine function f(i Integer): f(i)",
            new[] { "2:11 f", "3:31 f" }, DisplayName = "before the function")]
        [DataRow("define function f(i Integer) returns Integer: if i <= 1 then 1 else i * f(i - 1)\ndefine X: f(5)",
            new[] { "2:73 f", "3:11 f" }, DisplayName = "returns")]
        [DataRow("define function f(i Integer): f(i)\ndefine X: f(1)\ndefine Y: X + 1",
            new[] { "2:31 f", "3:11 f" }, DisplayName = "and one that references it")]
        [DataRow("define function f(i Integer): f(i)\ndefine X: f(1).value",
            new[] { "2:31 f", "3:11 f" }, DisplayName = "reading a member")]
        [DataRow("define function f(i Integer): g(i)\ndefine function g(i Integer): g(i)",
            new[] { "2:31 g", "3:31 g" }, DisplayName = "a function")]
        [DataRow("define function f(i Integer) returns Integer: g(i) + f(i)\ndefine function g(i Integer) returns Integer: g(i)",
            new[] { "2:47 g", "2:54 f", "3:47 g" }, DisplayName = "itself in another cycle")]
        [DataRow("define function f(i Integer) returns Integer: g(i) + h(i)\ndefine function g(i Integer) returns Integer: f(i)\ndefine function h(i Integer) returns Integer: g(i)\ndefine function k(i Integer) returns Integer: h(i)",
            new[] { "3:47 f", "5:47 h" }, DisplayName = "two ways round the cycle")]
        [DataRow("define A: A\ndefine B: A",
            new[] { "2:11 A", "3:11 A" }, DisplayName = "an expression")]
        [DataRow("define B: A\ndefine A: A",
            new[] { "2:11 A", "3:11 A" }, DisplayName = "an expression, first")]
        public void ADefinitionOutsideTheCycle_IsReportedOnItsOwnReferenceToTheCycle(string definitions, string[] errors) =>
            ShouldReportCycles(definitions, errors);

        [DataTestMethod]
        [DataRow("define A: A",
            new[] { "2:11 A" }, DisplayName = "itself")]
        [DataRow("define A: B\ndefine B: A",
            new[] { "3:11 A" }, DisplayName = "each other")]
        [DataRow("define B: A\ndefine A: B",
            new[] { "3:11 B" }, DisplayName = "each other, B first")]
        [DataRow("define A: B\ndefine B: C\ndefine C: A",
            new[] { "4:11 A" }, DisplayName = "three expressions")]
        [DataRow("define A: ({ 1, 2 }) X return A",
            new[] { "2:31 A" }, DisplayName = "in a return")]
        [DataRow("define A: (A) X return X",
            new[] { "2:12 A" }, DisplayName = "as a query source")]
        [DataRow("define A: A + 1",
            new[] { "2:11 A" }, DisplayName = "in an operator")]
        [DataRow("define A: if true then 1 else A",
            new[] { "2:31 A" }, DisplayName = "in a branch")]
        [DataRow("define A: ({ 1, 2 }) X aggregate R starting 0: R + A",
            new[] { "2:52 A" }, DisplayName = "in an aggregate")]
        [DataRow("define \"A B\": \"A B\"",
            new[] { "2:15 A B" }, DisplayName = "quoted name")]
        [DataRow("define A: f(1)\ndefine function f(i Integer): A",
            new[] { "3:31 A" }, DisplayName = "through a function")]
        [DataRow("define function f(i Integer): A\ndefine A: f(1)",
            new[] { "2:31 A" }, DisplayName = "through a function, first")]
        [DataRow("define A: f(1)\ndefine function f(i Integer) returns Integer: A",
            new[] { "3:47 A" }, DisplayName = "through a function that returns")]
        public void ExpressionsInACycle_AreReportedOnTheReferenceThatClosesTheCycle(string definitions, string[] errors) =>
            ShouldReportCycles(definitions, errors);

        [DataTestMethod]
        [DataRow("define A: ({ 1, 2 }) A return A", DisplayName = "an alias")]
        [DataRow("define A: ({ 1, 2 }) X let A: X return A", DisplayName = "a let")]
        [DataRow("define A: ({ 1, 2 }) X aggregate A starting 0: A + X", DisplayName = "an accumulator")]
        [DataRow("define A: Tuple { A: 1 }", DisplayName = "a tuple element")]
        [DataRow("define function f(f Integer): f", DisplayName = "an operand")]
        [DataRow("define function f(i Integer) returns Integer: external", DisplayName = "an external function")]
        public void ANameThatHidesTheDefinition_IsNoCycle(string definitions) => ShouldReportCycles(definitions, []);

        // The call does not call the function, so it has the error of its syntax and no other, also on a definition outside.
        [DataTestMethod]
        [DataRow("define fluent function f(i Integer): f(i)\ndefine X: (1).f()",
            "Function f(Integer) is a fluent function and can only be invoked with fluent syntax.")]
        [DataRow("define fluent function f(i Integer) returns Integer: f(i)\ndefine X: (1).f()",
            "Function f(Integer) is a fluent function and can only be invoked with fluent syntax.")]
        [DataRow("define function f(i Integer): i.f()\ndefine X: f(1)",
            "Call to f(Integer) uses fluent syntax, but the function f(Integer) of this library is not marked as fluent.")]
        public void ACallToItselfInTheWrongSyntax_HasTheErrorOfTheSyntaxOnly(string definitions, string error) =>
            Errors(Translate($"library Test\n{definitions}")[0]).Should().ContainSingle().Which.message.Should().Be(error);

        [DataTestMethod]
        [DataRow("define function f(i Integer): f(ToString(i))\ndefine function f(s String): s\ndefine X: f(1)", "String", "1", DisplayName = "to a later overload")]
        [DataRow("define function f(s String): s\ndefine function f(i Integer): f(ToString(i))\ndefine X: f(1)", "String", "1", DisplayName = "to an earlier overload")]
        [DataRow("define function f(i Integer): f(i, 1)\ndefine function f(i Integer, j Integer): i + j\ndefine X: f(1)", "Integer,Integer", 2, DisplayName = "with more operands")]
        [DataRow("define function f(d Decimal): f(1)\ndefine function f(i Integer): i\ndefine X: f(2.0)", "Integer", 1, DisplayName = "Decimal to Integer")]
        [DataRow("define function f(i Integer): f({ i })\ndefine function f(l List<Integer>): First(l)\ndefine X: f(1)", "List<Integer>", 1, DisplayName = "to a list")]
        [DataRow("define function f(l List<Integer>): f({ 'a' })\ndefine function f(l List<String>): First(l)\ndefine X: f({ 1 })", "List<String>", "a", DisplayName = "list to list")]
        [DataRow("define function f(t Choice<Integer, String>): f({ 1 })\ndefine function f(l List<Integer>): First(l)\ndefine X: f('a')", "List<Integer>", 1, DisplayName = "choice to list")]
        [DataRow("define fluent function f(i Integer): ToString(i).f()\ndefine fluent function f(s String): s\ndefine X: (1).f()", "String", "1", DisplayName = "fluent")]
        public void ACallToAnotherOverload_TranslatesAndEvaluates(string definitions, string signature, object expected)
        {
            var library = Translate($"library Test version '1.0.0'\n{definitions}")[0].ShouldSucceed();

            ShouldCallTheOverload(library, signature);
            RunDefinition<object>(library, "X").Should().Be(expected);
        }

        // Not evaluated: the C# generated for overloads that differ only in the element names of a tuple does not compile.
        [TestMethod]
        public void ACallToAnotherOverloadOnATuple_Translates() =>
            ShouldCallTheOverload(
                Translate("""
                    library Test version '1.0.0'
                    define function f(t Tuple { a Integer }): f(Tuple { b: 1 })
                    define function f(t Tuple { b Integer }): t.b
                    """)[0].ShouldSucceed(),
                "Tuple { b Integer }");

        [TestMethod]
        public void ACallToAnotherOverloadWithADecimal_TranslatesAndEvaluates()
        {
            var library = Translate("""
                library Test version '1.0.0'
                define function f(i Integer): f(1.0)
                define function f(d Decimal): d
                define X: f(1)
                """)[0].ShouldSucceed();

            ShouldCallTheOverload(library, "Decimal");
            RunDefinition<object>(library, "X").Should().Be(1.0m);
        }

        [TestMethod]
        public void ACallToAFunctionOfTheSameNameInAnIncludedLibrary_IsNoCycle()
        {
            var libraries = Translate(
                """
                library Inc version '1.0.0'
                define function f(i Integer): i + 1
                """,
                """
                library Test version '1.0.0'
                include Inc version '1.0.0' called Inc
                define function f(i Integer): Inc.f(i)
                define X: f(1)
                """);

            foreach (var library in libraries)
                library.ShouldSucceed();
            libraries[1].statements.OfType<FunctionDef>().Single().expression.Should().BeOfType<FunctionRef>()
                .Which.libraryName.Should().Be("Inc");

            object? result = null;
            CreateElmToolkit().AddElmLibraries(libraries).UseLibrarySetInvoker(invoker =>
                result = invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(), libraries[1].VersionedLibraryIdentifier!, "X"));
            result.Should().Be(2);
        }

        [DataTestMethod]
        [DataRow("define function f(i Integer): f(i)", "Inc.f(1)", "f", DisplayName = "function")]
        [DataRow("define function f(i Integer) returns Integer: f(i)", "Inc.f(1)", "f", DisplayName = "function that returns")]
        [DataRow("define function f(i Integer): f(i)\ndefine function f(s String): s", "Inc.f(1)", "f(Integer)", DisplayName = "overload")]
        [DataRow("define f: f", "Inc.f", "f", DisplayName = "expression")]
        public void AReferenceToACycleInAnIncludedLibrary_IsReported(string included, string reference, string name)
        {
            var libraries = Translate(
                $"library Inc\n{included}\ndefine function g(i Integer): i",
                $"library Test\ninclude Inc called Inc\ndefine X: {reference}\ndefine Clean: Inc.g(1)");

            Errors(libraries[0]).Should().ContainSingle().Which.message.Should().Be(CircularReference(name));
            Errors(libraries[1]).Should().ContainSingle().Which.message.Should().Be(CircularReference(name));
        }

        [DataTestMethod]
        [DataRow("define Clean: 1 + 1\ndefine function f(i Integer): f(i)", "f", DisplayName = "before a function")]
        [DataRow("define function f(i Integer): f(i)\ndefine Clean: 1 + 1", "f", DisplayName = "after a function")]
        [DataRow("define Clean: 1 + 1\ndefine function f(i Integer) returns Integer: f(i)", "f", DisplayName = "before a function that returns")]
        [DataRow("define Clean: 1 + 1\ndefine A: A", "A", DisplayName = "before an expression")]
        public void TheOtherDefinitionsOfTheLibrary_AreWrittenToElm(string definitions, string inCycle)
        {
            var library = Translate($"library Test version '1.0.0'\n{definitions}")[0];

            Errors(library).Should().ContainSingle().Which.message.Should().Be(CircularReference(inCycle));
            var written = Library.ParseFromJson(library.SerializeToJson());
            written.statements.Select(statement => statement.name).Should().BeEquivalentTo("Clean", inCycle);
            var clean = written.statements.Single(statement => statement.name == "Clean");
            clean.GetErrors().Should().BeEmpty();
            clean.expression.Should().BeOfType<Add>().Which.operand.Should().AllBeOfType<Literal>();
        }

        // The call has the type the function declares, so nothing that uses it is untyped, and is named with its operand types, so
        // that it does not refer to the function.
        [TestMethod]
        public void TheCallThatClosesACycle_HasTheDeclaredTypeAndDoesNotReferToTheFunction()
        {
            var library = Translate("library Test\ndefine function f(i Integer) returns String: f(i)")[0];

            var function = library.statements.Should().ContainSingle().Which.Should().BeOfType<FunctionDef>().Subject;
            function.resultTypeSpecifier.Should().Be(SystemTypes.StringType);
            var call = function.expression.Should().BeOfType<FunctionRef>().Subject;
            call.name.Should().Be("f(Integer)");
            call.operand.Should().ContainSingle().Which.Should().BeOfType<OperandRef>();
            call.resultTypeSpecifier.Should().Be(SystemTypes.StringType);
        }

        [DataTestMethod]
        [DataRow("define function f(i Integer) returns Integer: f(i)\ndefine X: f(1)", DisplayName = "itself")]
        [DataRow("define function f(i Integer) returns Integer: g(i)\ndefine function g(i Integer) returns Integer: f(i)\ndefine X: f(1)", DisplayName = "each other")]
        [DataRow("define fluent function f(i Integer) returns Integer: f(i)\ndefine X: (1).f()", DisplayName = "in the wrong syntax")]
        [DataRow("define function rank(t Tuple { rank Integer }) returns Integer: First((({ t }) X sort by rank($this))).rank\ndefine X: rank(Tuple { rank: 1 })", DisplayName = "in a sort, named as the element sorted by")]
        public void ALibraryWithACycle_DoesNotCompile(string definitions)
        {
            var library = Translate($"library Test version '1.0.0'\n{definitions}")[0];

            // Compiled only: a function that calls itself without end would take the test host down.
            var compile = () => CreateElmToolkit().AddElmLibraries(library).CompileToAssemblies();
            compile.Should().Throw<Exception>().Which.ToString().Should().Contain("does not contain a definition for");
        }

        [TestMethod]
        public void TheErrorsInTheArgumentsOfTheCallThatClosesACycle_AreReportedAtTheirPositions() =>
            Errors(Translate("library Test\ndefine function f(i Integer): f(Missing)")[0])
                .Select(error => $"{error.startLine}:{error.startChar} {error.message}")
                .Should().BeEquivalentTo(
                    "2:33 Could not resolve identifier Missing in the current library.",
                    $"2:31 {CircularReference("f")}");

        // The error of a conversion whose library is not included is found after the function is built.
        [TestMethod]
        public void AConversionInTheArgumentsOfTheCallThatClosesACycle_IsReported() =>
            Errors(Translate("""
                library Test
                using FHIR version '4.0.1'
                context Patient
                define function f(b Boolean): f(First([Patient]).active = true)
                """)[0])
                .Select(error => error.message).Should().HaveCount(2)
                .And.Contain(CircularReference("f"))
                .And.Contain(message => message.Contains("FHIRHelpers.ToBoolean"));

        // The birth date an age operator reads comes from the Patient definition.
        [TestMethod]
        public void APatientDefinitionThatReadsItsOwnAge_IsReported() =>
            Errors(Translate("library Test\nusing FHIR version '4.0.1'\ndefine Patient: AgeInYears()")[0])
                .Should().ContainSingle().Which.message.Should().Be(CircularReference("Patient"));

        // The include that closes the cycle is not resolved, so a call through it does not resolve either.
        [DataTestMethod]
        [DataRow("", DisplayName = "no return type")]
        [DataRow(" returns Integer", DisplayName = "returns")]
        public void FunctionsThatCallEachOtherAcrossAnIncludeCycle_ReportTheIncludeCycle(string returns)
        {
            var libraries = Translate(
                $"library One\ninclude Two called T\ndefine function f(i Integer){returns}: T.g(i)",
                $"library Two\ninclude One called O\ndefine function g(i Integer){returns}: O.f(i)");

            Errors(libraries[0]).Should().BeEmpty();
            Errors(libraries[1]).Select(error => error.message).Should().BeEquivalentTo(
                "Unable to resolve library: One. Its includes form a cycle, which CQL does not allow: One, which includes Two, which includes One.",
                "Could not resolve call to f(Integer).");
        }

        [TestMethod]
        public void AFunctionThatCallsItselfThroughAnIncludeOfItsOwnLibrary_ReportsTheIncludeCycle()
        {
            var library = Translate("library Self\ninclude Self called S\ndefine function f(i Integer): S.f(i)")[0];

            Errors(library).Select(error => error.message).Should().BeEquivalentTo(
                "Unable to resolve library: Self. Its includes form a cycle, which CQL does not allow: Self, which includes Self.",
                "Could not resolve call to f(Integer).");
        }

        [TestMethod]
        public void AParameterThatDefaultsToItself_IsNotResolved() =>
            Errors(Translate("library Test\nparameter P Integer default P")[0]).Should().ContainSingle()
                .Which.message.Should().Be("Could not resolve identifier P in the current library.");

        // The one function whose body is a call is the one that calls the other overload.
        private static void ShouldCallTheOverload(Library library, string signature)
        {
            var call = library.statements.OfType<FunctionDef>().Select(f => f.expression).OfType<FunctionRef>().Should().ContainSingle().Subject;
            call.name.Should().Be("f");
            call.libraryName.Should().BeNull();
            string.Join(",", call.signature.Select(type => type.ToString())).Should().Be(signature);
        }

        private static string CircularReference(string name) =>
            $"Cannot resolve reference to expression or function {name} because it results in a circular reference.";

        // Every error of the library is a circular reference, at the position and with the name given.
        private static void ShouldReportCycles(string definitions, string[] errors) =>
            Errors(Translate($"library Test\n{definitions}")[0])
                .Select(error => $"{error.startLine}:{error.startChar} {error.message}")
                .Should().BeEquivalentTo(errors.Select(error => error.Split(' ', 2) is [var position, var name]
                    ? $"{position} {CircularReference(name)}"
                    : throw new ArgumentException($"'{error}' is not written as 'line:column name'.")));

        private static CqlToElmError[] Errors(Library library) =>
            [.. library.GetErrors().Where(error => error.errorSeverity == ErrorSeverity.error)];

        private static Library[] Translate(params string[] cqls) => CreateCqlToolkit().MakeLibraries(cqls);
    }
}
