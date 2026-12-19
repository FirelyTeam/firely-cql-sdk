/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Collections;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// A call qualified by the alias of an included library searches only that library, as the spec says ("If a library
    /// name is provided, only that library will be searched for a resolution") and the reference translator does: it
    /// calls a function the library defines, and is reported when the library defines none that applies, even when a
    /// System operator of that name would.
    /// </summary>
    [TestClass]
    public class LibraryQualifiedCallTest : Base
    {
        private const string WithUnion = """
            library WithUnion version '1.0.0'
            define function Union(a List<Integer>, b List<Integer>): a
            define function Other(a Integer): a
            """;

        private const string WithoutUnion = """
            library WithoutUnion version '1.0.0'
            define function Other(a Integer): a
            """;

        private static CqlToolkit Toolkit(string included)
        {
            var toolkit = CreateCqlToolkit();
            toolkit.MakeLibrary(included);
            return toolkit;
        }

        private static string Caller(string included, string expression) => $"""
            library Caller version '1.0.0'
            include {included} version '1.0.0' called L
            define X: {expression}
            """;

        private static Expression X(Library library) => library.ShouldDefine<ExpressionDef>("X").expression;

        [TestMethod]
        public void A_Function_The_Library_Defines_Is_Called()
        {
            var toolkit = Toolkit(WithUnion);
            var library = toolkit.MakeLibrary(Caller("WithUnion", "L.Union({1}, {2})"));

            var call = X(library).Should().BeOfType<FunctionRef>().Subject;
            call.name.Should().Be("Union");
            call.libraryName.Should().Be("L");
            call.GetErrors().Should().BeEmpty();

            using var invoker = toolkit.CreateLibrarySetInvoker();
            invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(), library.VersionedLibraryIdentifier!, "X")
                .Should().BeAssignableTo<IEnumerable>().Which.Cast<object?>().Should().Equal(1);
        }

        [TestMethod]
        // The library defines Union, but not for these operands: the System Union, which takes them, is not called.
        [DataRow("WithUnion", "L.Union({1}, {'a'})", "Union", "List<Integer>, List<String>")]
        [DataRow("WithUnion", "L.Union({1}, {2.0})", "Union", "List<Integer>, List<Decimal>")]
        // The library defines no function of the name.
        [DataRow("WithUnion", "L.Exists({1})", "Exists", "List<Integer>")]
        [DataRow("WithoutUnion", "L.Union({1}, {2})", "Union", "List<Integer>, List<Integer>")]
        [DataRow("WithoutUnion", "L.Exists({1})", "Exists", "List<Integer>")]
        [DataRow("WithoutUnion", "L.ToString(1)", "ToString", "Integer")]
        public void A_System_Operator_Is_Not_Called_Through_The_Library(string included, string expression, string name, string signature)
        {
            var library = Toolkit(included == "WithUnion" ? WithUnion : WithoutUnion).MakeLibrary(
                Caller(included, expression),
                $"Could not resolve call to operator {name} with signature ({signature}).");

            var call = X(library).Should().BeOfType<FunctionRef>().Subject;
            call.name.Should().Be(name);
            call.libraryName.Should().Be("L");
        }

        // An include of an included library is not an include of the caller, so the unresolved call does not name it.
        [TestMethod]
        public void A_Call_Through_An_Include_Of_An_Include_Is_Reported_Without_A_Library()
        {
            var toolkit = CreateCqlToolkit();
            toolkit.MakeLibrary("""
                library Inner version '1.0.0'
                define function Deep(a Integer): a
                """);
            toolkit.MakeLibrary("""
                library Middle version '1.0.0'
                include Inner version '1.0.0' called B
                """);
            var library = toolkit.MakeLibrary(Caller("Middle", "L.B.Deep(1)"),
                "Could not resolve call to operator Deep with signature (Integer).");

            var call = X(library).Should().BeOfType<FunctionRef>().Subject;
            call.name.Should().Be("Deep");
            call.libraryName.Should().BeNull();
        }

        [TestMethod]
        public void An_Unqualified_Call_Is_The_System_Operator_Although_An_Included_Library_Defines_The_Function()
        {
            var library = Toolkit(WithUnion).MakeLibrary(Caller("WithUnion", "Union({1}, {2})"));

            X(library).Should().BeOfType<Union>();
        }

        // System names the model, not a library, so it cannot qualify a call. The reference translator rejects the call
        // too, with another message ("Could not resolve identifier System in the current library.").
        [TestMethod]
        [DataRow("System.Union({1}, {2})")]
        [DataRow("System.ToString(1)")]
        public void System_Does_Not_Qualify_A_Call(string expression) =>
            Toolkit(WithoutUnion).MakeLibrary(Caller("WithoutUnion", expression), "A reference to a type is unexpected at this point.");

        [TestMethod]
        public void A_FHIRHelpers_Function_Named_As_A_System_Operator_Is_Called()
        {
            var library = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library Caller version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'
                context Patient
                define X: FHIRHelpers.ToDate(Patient.birthDate)
                define Converted: Patient.birthDate < @2020-01-01
                """);

            var call = X(library).Should().BeOfType<FunctionRef>().Subject;
            call.name.Should().Be("ToDate");
            call.libraryName.Should().Be("FHIRHelpers");

            // The conversion the translator inserts calls the same function.
            var inserted = library.ShouldDefine<ExpressionDef>("Converted").expression.Should().BeOfType<Less>().Subject.operand[0];
            inserted.Should().BeOfType<FunctionRef>().Which.Should().Match<FunctionRef>(f => f.name == "ToDate" && f.libraryName == "FHIRHelpers");
        }
    }
}
