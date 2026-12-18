/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// A mistake is reported once, at the text that makes it, with a message that names it: an error of an operand is
    /// kept, and does not bring a second error from the expression around it.
    /// </summary>
    [TestClass]
    public class ReportedDiagnosticsTest : Base
    {
        #region An operand out of range

        [DataTestMethod]
        [DataRow("Interval[3000000000, 5]", 20, 29)]
        [DataRow("Interval[5, 3000000000]", 23, 32)]
        [DataRow("Coalesce(3000000000, 1)", 20, 29)]
        public void A_Number_Out_Of_Range_Keeps_Its_Own_Error_In_A_Call_That_Does_Not_Resolve(string expression, int startChar, int endChar)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library OperandOutOfRange version '1.0.0'

                define X: {expression}
                """, "Unparseable numeric literal '3000000000'.");

            ShouldBeAt(library.GetErrors().Single(), 3, startChar, 3, endChar);
        }

        // An operator such as + still adds a second error (tracked in #2170).
        [DataTestMethod]
        [DataRow("3000000000 in { 1 }")]
        [DataRow("{ 1 } contains 3000000000")]
        [DataRow("Abs(3000000000)")]
        [DataRow("F(3000000000)")]
        public void A_Number_Out_Of_Range_Is_The_Only_Error_Of_A_Membership_Or_Function_Call(string expression)
        {
            CreateCqlToolkit().MakeLibrary($"""
                library OperandOutOfRangeInCall version '1.0.0'

                define function F(x Integer): x
                define X: {expression}
                """, "Unparseable numeric literal '3000000000'.");
        }

        [TestMethod]
        public void A_Wrong_Number_Of_Arguments_Is_Still_Reported_Beside_A_Number_Out_Of_Range()
        {
            CreateCqlToolkit().MakeLibrary("""
                library OperandOutOfRangeArity version '1.0.0'

                define function G(x Integer): x
                define function G(x String): x
                define X: G(3000000000, 1)
                """,
                "Could not resolve call to operator G with signature ((missing), Integer).",
                "Unparseable numeric literal '3000000000'.");
        }

        [TestMethod]
        public void The_Error_Of_A_Negative_Quantity_Covers_Its_Sign()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library NegativeQuantity version '1.0.0'

                define X: -1.00000000000000000000000000001 'mg'
                """, "Quantity values must be representable exactly*");

            ShouldBeAt(library.GetErrors().Single(), 3, 11, 3, 47);
        }

        [TestMethod]
        public void A_Failed_Interval_Of_Typed_Bounds_Still_Reports_The_Resolution()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IntervalOfWrongBounds version '1.0.0'

                define X: Interval['a', 5]
                """, "Could not resolve call to operator Interval with signature (String, Integer).");

            var interval = library.ShouldDefine<ExpressionDef>("X").expression.Should().BeOfType<Interval>().Subject;
            interval.low.Should().BeOfType<Literal>().Which.value.Should().Be("a");
            interval.high.Should().BeOfType<Literal>().Which.value.Should().Be("5");
        }

        #endregion

        #region Terminology references in definitions

        private static Library TranslateWithTerminology(string definitions, params string[] errors)
        {
            var included = CqlLibraryString.Parse("""
                library Terminology version '1.0.0'

                codesystem "CS": 'http://example.org/cs'
                code "Code": '1' from "CS"
                """);
            var including = CqlLibraryString.Parse($"""
                library UsesTerminology version '1.0.0'

                include Terminology version '1.0.0' called A

                {definitions}
                """);
            var library = CreateCqlToolkit().AddCqlLibraries([included, including]).TranslateToElm()
                                            .ArtifactsById[including].ResultElmLibrary!;
            if (errors.Length == 0)
                library.ShouldSucceed();
            else
                library.ShouldReportError(errors);
            return library;
        }

        [TestMethod]
        public void An_Unresolved_Code_System_Of_A_Value_Set_Is_Reported_At_The_Reference()
        {
            var library = TranslateWithTerminology("""valueset "V": 'http://example.org/vs' codesystems { A."CS", A."Typo" }""",
                "Could not resolve identifier Typo in library Terminology.");
            ShouldBeAt(library.GetErrors().Single(), 5, 61, 5, 68);
        }

        [TestMethod]
        public void An_Unresolved_Code_System_Of_A_Code_Is_Reported_At_The_Reference()
        {
            var library = TranslateWithTerminology("""code "C": '1' from A."Typo" """,
                "Could not resolve identifier Typo in library Terminology.");
            ShouldBeAt(library.GetErrors().Single(), 5, 20, 5, 27);
        }

        [TestMethod]
        public void An_Unresolved_Code_System_In_The_Library_Itself_Is_Reported()
        {
            TranslateWithTerminology("""
                codesystem "Local": 'http://example.org/local'
                code "C": '1' from "Typo"
                valueset "V": 'http://example.org/vs' codesystems { "Local", "Typo" }
                """,
                "Could not resolve identifier Typo in the current library.",
                "Could not resolve identifier Typo in the current library.");
        }

        [TestMethod]
        public void An_Unresolved_Code_Of_A_Concept_Is_Reported()
        {
            TranslateWithTerminology("""concept "K": { A."Code", A."Typo" }""",
                "Could not resolve identifier Typo in library Terminology.");
        }

        [TestMethod]
        public void A_Reference_To_A_Definition_Of_Another_Kind_Is_Reported()
        {
            // A code is not a code system.
            TranslateWithTerminology("""code "C": '1' from A."Code" """,
                "Could not resolve identifier Code in library Terminology.");
        }

        [TestMethod]
        public void A_Terminology_Definition_May_Name_One_Declared_After_It()
        {
            TranslateWithTerminology("""
                code "C": '1' from "Later"
                concept "K": { "C" }
                valueset "V": 'http://example.org/vs' codesystems { "Later" }
                codesystem "Later": 'http://example.org/later'
                """);
        }

        [TestMethod]
        public void A_Code_System_Of_An_Elm_Reference_Library_Resolves()
        {
            var referenceLibrary = new Library
            {
                identifier = new VersionedIdentifier { id = "Z", version = "1.0.0" },
                codeSystems = [new CodeSystemDef { name = "CS", id = "http://example.org/cs", accessLevel = AccessModifier.Public }],
                codes = [new CodeDef { name = "Code", id = "1", codeSystem = new CodeSystemRef { name = "CS" }, accessLevel = AccessModifier.Public }],
            };
            var source = CqlLibraryString.Parse("""
                library UsesElmTerminology version '1.0.0'
                include Z version '1.0.0'
                code "C": '1' from Z."CS"
                concept "K": { Z."Code" }
                valueset "V": 'http://example.org/vs' codesystems { Z."CS" }
                """);

            CreateCqlToolkit().AddReferenceLibraries([referenceLibrary]).AddCqlLibraries([source])
                              .TranslateToElm().ArtifactsById[source].ResultElmLibrary!
                              .ShouldSucceed();
        }

        [TestMethod]
        public void A_Reference_Into_An_Include_That_Does_Not_Resolve_Reports_Only_The_Include()
        {
            CreateCqlToolkit().MakeLibrary("""
                library MissingTerminology version '1.0.0'

                include Missing version '1.0.0' called M

                code "C": '1' from M."CS"
                """, "Unable to resolve library: Missing version '1.0.0'*");
        }

        [TestMethod]
        public void A_Reference_Through_An_Alias_That_Is_No_Include_Is_Reported()
        {
            CreateCqlToolkit().MakeLibrary("""
                library NoSuchAlias version '1.0.0'

                code "C": '1' from Nope."CS"
                """, "Could not resolve identifier CS in library Nope.");
        }

        #endregion

        #region Membership

        // An operand typed Any ties the List and Interval overloads.
        [DataTestMethod]
        [DataRow("5 in null", "In(Integer, Any)")]
        [DataRow("null contains 5", "Contains(Any, Integer)")]
        [DataRow("5 in (null as Any)", "In(Integer, Any)")]
        public void An_Ambiguous_Membership_Is_Reported_As_Ambiguous(string expression, string call)
        {
            CreateCqlToolkit().MakeLibrary($"""
                library AmbiguousMembership version '1.0.0'

                define X: {expression}
                """, $"Call to operator {call} is ambiguous with*");
        }

        #endregion

        #region A member of a function name

        [DataTestMethod]
        [DataRow("H.x")]
        [DataRow("H.x.y")]
        [DataRow("from H.x X return X")]
        [DataRow("from H.x.y X return X")]
        public void A_Member_Of_A_Function_Name_Is_Reported_Once(string expression)
        {
            CreateCqlToolkit().MakeLibrary($"""
                library MemberOfFunction version '1.0.0'

                define function H(x Integer): x
                define r: {expression}
                """, "Could not resolve identifier H in the current library.");
        }

        #endregion

        #region Timing phrases

        [TestMethod]
        public void An_Unresolved_Start_On_The_Left_Of_Within_Is_Reported_At_Its_Keyword()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library StartsWithin version '1.0.0'

                define X: @2020-01-01 starts within 3 days of @2020-01-02
                """, "Could not resolve call to operator Start with signature (Date).");

            ShouldBeAt(library.GetErrors().Single(), 3, 23, 3, 28);
        }

        [DataTestMethod]
        [DataRow("@2020-01-01 3 days before start @2020-01-02", "Start", 37, 41)]
        [DataRow("@2020-01-01 3 days after end @2020-01-02", "End", 36, 38)]
        [DataRow("@2020-01-01 starts 3 days before @2020-01-02", "Start", 23, 28)]
        [DataRow("@2020-01-01 ends before @2020-01-02", "End", 23, 26)]
        [DataRow("@2020-01-01 3 days or less before start @2020-01-02", "Start", 45, 49)]
        public void An_Unresolved_Start_Or_End_Before_Or_After_Is_Reported_Once_At_Its_Keyword(string expression, string @operator, int startChar, int endChar)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library BeforeStart version '1.0.0'

                define X: {expression}
                """, $"Could not resolve call to operator {@operator} with signature (Date).");

            ShouldBeAt(library.GetErrors().Single(), 3, startChar, 3, endChar);
        }

        [TestMethod]
        public void An_Unresolved_Start_Keeps_The_Error_Of_The_Quantity()
        {
            CreateCqlToolkit().MakeLibrary("""
                library BeforeStartQuantity version '1.0.0'

                define X: @2020-01-01 1.00000000000000000000000000001 days before start @2020-01-02
                """,
                "Quantity values must be representable exactly*",
                "Could not resolve call to operator Start with signature (Date).");
        }

        #endregion

        private static void ShouldBeAt(CqlToElmError error, int startLine, int startChar, int endLine, int endChar) =>
            (error.startLine, error.startChar, error.endLine, error.endChar)
                .Should().Be((startLine, startChar, endLine, endChar), because: error.message);
    }
}
