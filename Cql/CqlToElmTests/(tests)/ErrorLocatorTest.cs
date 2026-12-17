/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    using DateTime = Hl7.Cql.Elm.DateTime;

    /// <summary>
    /// Locators follow the reference translator: 1-based characters, a span running from the first character of
    /// the first token through the last character of the last token, and <c>line:char</c> for a single character.
    /// </summary>
    [TestClass]
    public class ErrorLocatorTest : Base
    {
        [TestMethod]
        public void Errors_Carry_The_Position_Of_The_Expression_They_Are_Reported_On()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library ErrorLocatorTest version '1.0.0'

                using Unknown version '1.0.0'

                define "Unresolved Identifier": NoSuchThing + 1

                define "Unresolved Overload": Length(1, 2)

                define "Case Mismatch":
                  case 1
                    when 'a' then 1
                    else 2
                  end

                define "Unresolved Source": NoSuchDefine E return E

                define "Duplicate": 1

                define "Duplicate": 2
                """,
                "Identifier Duplicate is already in use in this library.",
                "Model Unknown version 1.0.0 is not available.",
                "Could not resolve identifier NoSuchThing in the current library.",
                "Could not resolve call to operator Length with signature (Integer, Integer).",
                // Left loose: this message currently names the expected and found types the wrong way round and ends
                // in a stray quote; the test is about its position, not its text.
                "Expected an expression of type *",
                "Could not resolve identifier NoSuchDefine in the current library.");

            var errors = library.GetErrors();
            errors.Should().AllSatisfy(e =>
            {
                e.startLineSpecified.Should().BeTrue();
                e.startCharSpecified.Should().BeTrue();
                e.endLineSpecified.Should().BeTrue();
                e.endCharSpecified.Should().BeTrue();
            });

            ShouldBeAt(errors, "Model Unknown*", 3, 1, 3, 29);
            ShouldBeAt(errors, "*NoSuchThing*", 5, 33, 5, 43);
            ShouldBeAt(errors, "*operator Length*", 7, 31, 7, 42);
            ShouldBeAt(errors, "Expected an expression*", 11, 5, 11, 19);
            ShouldBeAt(errors, "*NoSuchDefine*", 15, 29, 15, 40);
            ShouldBeAt(errors, "*Duplicate*", 19, 1, 19, 21);
        }

        [TestMethod]
        public void Errors_Name_The_Library_They_Are_Found_In()
        {
            var included = CqlLibraryString.Parse("""
                library Inc version '1.0.0'

                define function F(x Integer): x + 'a'
                """);
            var including = CqlLibraryString.Parse("""
                library Lib1 version '2.0.0'

                include Inc version '1.0.0'
                include Missing version '1.0.0'

                define X: Inc.F('a')
                define Y: 1 + 'a'
                """);
            var artifacts = CreateCqlToolkit().AddCqlLibraries([included, including]).TranslateToElm().ArtifactsById;

            var includedErrors = artifacts[included].ResultElmLibrary!.GetErrors();
            includedErrors.Should().NotBeEmpty().And.AllSatisfy(e =>
            {
                e.libraryId.Should().Be("Inc");
                e.libraryVersion.Should().Be("1.0.0");
                e.librarySystem.Should().BeNull();
            });

            // The errors about the include that cannot be found and the call into the other library belong here too.
            var includingErrors = artifacts[including].ResultElmLibrary!.GetErrors();
            includingErrors.Should().HaveCountGreaterThanOrEqualTo(3).And.AllSatisfy(e =>
            {
                e.libraryId.Should().Be("Lib1");
                e.libraryVersion.Should().Be("2.0.0");
                e.errorSeveritySpecified.Should().BeTrue();
            });
        }

        [TestMethod]
        public void An_Error_Reached_Through_Two_Includes_Names_The_Library_It_Is_In()
        {
            // A is translated first, and reaches C's error through B's definition.
            var a = CqlLibraryString.Parse("""
                library A version '1.0.0'
                include B version '1.0.0'
                define X: B.Q
                """);
            var b = CqlLibraryString.Parse("""
                library B version '1.0.0'
                include C version '1.0.0'
                define Q: C.P
                """);
            var c = CqlLibraryString.Parse("""
                library C version '1.0.0'
                using Unknown version '1.0.0'
                define P: null as Procedure
                """);
            var artifacts = CreateCqlToolkit().AddCqlLibraries([a, b, c]).TranslateToElm().ArtifactsById;

            var typeError = artifacts[c].ResultElmLibrary!.GetErrors().Single(e => e.message == "A named type is required in this context.");
            typeError.libraryId.Should().Be("C");
            artifacts[a].ResultElmLibrary!.GetErrors().Should().Contain(typeError);
            artifacts[b].ResultElmLibrary!.GetErrors().Should().Contain(typeError);
        }

        [TestMethod]
        public void Errors_Of_An_Elm_Reference_Library_Name_That_Library_And_Keep_Their_Positions()
        {
            // The ELM of a reference library is the caller's; its errors are named after it, but not positioned here.
            var type = new NamedTypeSpecifier { name = new System.Xml.XmlQualifiedName($"{{{SystemUri}}}Integer") }
                .AddError("An error in the reference library.");
            var referenceLibrary = new Library
            {
                identifier = new VersionedIdentifier { id = "Z", system = "Ns", version = "1.0.0" },
                statements = [new ExpressionDef { name = "P", accessLevel = AccessModifier.Public, resultTypeSpecifier = type }],
            };
            var source = CqlLibraryString.Parse("""
                library A version '1.0.0'
                include Ns.Z version '1.0.0'
                define X: Z.P
                """);

            var library = CreateCqlToolkit().AddReferenceLibraries([referenceLibrary]).AddCqlLibraries([source])
                                            .TranslateToElm().ArtifactsById[source].ResultElmLibrary!;

            var error = library.GetErrors().Should().ContainSingle().Subject;
            error.message.Should().Be("An error in the reference library.");
            (error.libraryId, error.librarySystem, error.libraryVersion).Should().Be(("Z", "Ns", "1.0.0"));
            error.HasPosition().Should().BeFalse();
        }

        [TestMethod]
        public void Errors_Of_An_Elm_Reference_Library_That_Cannot_Be_Referenced_Are_Left_As_They_Are()
        {
            // Two definitions named P make the library impossible to reference, so its ELM is not changed.
            var type = new NamedTypeSpecifier { name = new System.Xml.XmlQualifiedName($"{{{SystemUri}}}Integer") }
                .AddError("An error in the reference library.");
            var error = type.annotation.OfType<CqlToElmError>().Single();
            var referenceLibrary = new Library
            {
                identifier = new VersionedIdentifier { id = "Z", version = "1.0.0" },
                statements =
                [
                    new ExpressionDef { name = "P", accessLevel = AccessModifier.Public, resultTypeSpecifier = type },
                    new ExpressionDef { name = "P", accessLevel = AccessModifier.Public, resultTypeSpecifier = SystemTypes.IntegerType },
                ],
            };
            var source = CqlLibraryString.Parse("""
                library A version '1.0.0'
                include Z version '1.0.0'
                define X: Z.P
                """);

            var library = CreateCqlToolkit().AddReferenceLibraries([referenceLibrary]).AddCqlLibraries([source])
                                            .TranslateToElm().ArtifactsById[source].ResultElmLibrary!;

            library.GetErrors().Should().NotContain(error)
                   .And.ContainSingle(e => e.message.Contains("Z") && e.message.Contains("'P'"));
            error.libraryId.Should().BeNull();
        }

        [TestMethod]
        public void An_Error_On_A_Choice_Alternative_Of_Another_Library_Does_Not_Hide_Its_Members()
        {
            // The error on the Quantity alternative is the reference library's: navigating into the choice still
            // finds Quantity.value, and the error keeps the position the ELM gives it, which is none.
            var quantity = new NamedTypeSpecifier { name = new System.Xml.XmlQualifiedName($"{{{SystemUri}}}Quantity") }
                .AddError("An error in the reference library.");
            var error = quantity.annotation.OfType<CqlToElmError>().Single();
            var referenceLibrary = new Library
            {
                identifier = new VersionedIdentifier { id = "Z", version = "1.0.0" },
                statements = [new ExpressionDef
                {
                    name = "P",
                    accessLevel = AccessModifier.Public,
                    resultTypeSpecifier = new ChoiceTypeSpecifier(quantity, SystemTypes.IntegerType),
                }],
            };
            var source = CqlLibraryString.Parse("""
                library A version '1.0.0'
                include Z version '1.0.0'
                define X: Z.P.value
                """);

            var library = CreateCqlToolkit().AddReferenceLibraries([referenceLibrary]).AddCqlLibraries([source])
                                            .TranslateToElm().ArtifactsById[source].ResultElmLibrary!;

            library.statements.Single(s => s.name == "X").resultTypeSpecifier.Should().Be(SystemTypes.DecimalType);
            error.libraryId.Should().Be("Z");
            error.HasPosition().Should().BeFalse();
        }

        [DataTestMethod]
        [DataRow("A")]  // translated before Ns.Z
        [DataRow("Zz")] // translated after Ns.Z
        public void Errors_Of_An_Included_Library_With_A_Namespace_Name_That_Library_Whichever_Is_Built_First(string includer)
        {
            var including = CqlLibraryString.Parse($"""
                library {includer} version '1.0.0'
                include Ns.Z version '2.0.0'
                define X: Z.P
                """);
            var included = CqlLibraryString.Parse("""
                library Ns.Z version '2.0.0'
                using Unknown version '1.0.0'
                define P: null as Procedure
                define Q: 1 + 'a'
                """);
            var artifacts = CreateCqlToolkit().AddCqlLibraries([including, included]).TranslateToElm().ArtifactsById;

            var includedLibrary = artifacts[included].ResultElmLibrary!;
            var includedErrors = includedLibrary.GetErrors();
            includedErrors.Should().HaveCount(3).And.AllSatisfy(e =>
            {
                (e.libraryId, e.librarySystem, e.libraryVersion).Should().Be(("Z", "Ns", "2.0.0"));
                e.HasPosition().Should().BeTrue();
            });

            // The including library reaches Z's type error, which still names Z.
            var typeError = includedErrors.Single(e => e.message == "A named type is required in this context.");
            artifacts[including].ResultElmLibrary!.GetErrors().Should().ContainSingle().Which.Should().BeSameAs(typeError);
        }

        [TestMethod]
        public void An_Error_Reached_Through_A_Diamond_Of_Includes_Names_The_Library_It_Is_In()
        {
            var a = CqlLibraryString.Parse("""
                library A version '1.0.0'
                include B version '1.0.0'
                include C version '1.0.0'
                define X: B.Q
                define Y: C.R
                """);
            var b = CqlLibraryString.Parse("""
                library B version '1.0.0'
                include D version '1.0.0'
                define Q: D.P
                """);
            var c = CqlLibraryString.Parse("""
                library C version '1.0.0'
                include D version '1.0.0'
                define R: D.P
                """);
            var d = CqlLibraryString.Parse("""
                library D version '1.0.0'
                using Unknown version '1.0.0'
                define P: null as Procedure
                """);
            var artifacts = CreateCqlToolkit().AddCqlLibraries([a, b, c, d]).TranslateToElm().ArtifactsById;

            var typeError = artifacts[d].ResultElmLibrary!.GetErrors().Single(e => e.message == "A named type is required in this context.");
            (typeError.libraryId, typeError.startLine, typeError.startChar).Should().Be(("D", 3, 19));
            foreach (var library in new[] { a, b, c })
                artifacts[library].ResultElmLibrary!.GetErrors().Should().ContainSingle().Which.Should().BeSameAs(typeError);
        }

        [TestMethod]
        public void Errors_Of_An_Included_Library_That_Is_Never_Built_Keep_That_Library_And_Its_Positions()
        {
            // Only the including library is converted, so the included library is visited but never built.
            var toolkit = CreateCqlToolkit().AddCqlLibraries([CqlLibraryString.Parse("""
                library Z version '2.0.0'
                using Unknown version '1.0.0'
                define P: null as Procedure
                """)]);

            var library = toolkit.GetCqlToElmConverter().ConvertLibrary("""
                library A version '1.0.0'
                include Z version '2.0.0'
                define X: Z.P
                """);

            var error = library.GetErrors().Should().ContainSingle().Subject;
            (error.libraryId, error.libraryVersion, error.startLine, error.startChar).Should().Be(("Z", "2.0.0", 3, 19));
        }

        [TestMethod]
        public void Errors_Of_An_Included_Library_Reached_Through_A_Reference_Keep_That_Library()
        {
            // A is translated before Z, and its references share the result types of Z's definitions, which carry Z's
            // errors; those errors still name Z and keep Z's positions.
            var including = CqlLibraryString.Parse("""
                library A version '1.0.0'
                include Z version '2.0.0'
                define X: Z.P
                define Y: Z.F(1)
                """);
            var included = CqlLibraryString.Parse("""
                library Z version '2.0.0'
                using Unknown version '1.0.0'
                define P: null as Procedure
                define function F(x Integer): null as Encounter
                """);
            var artifacts = CreateCqlToolkit().AddCqlLibraries([including, included]).TranslateToElm().ArtifactsById;

            var includedErrors = artifacts[included].ResultElmLibrary!.GetErrors();
            includedErrors.Should().HaveCount(3).And.AllSatisfy(e =>
            {
                e.libraryId.Should().Be("Z");
                e.libraryVersion.Should().Be("2.0.0");
            });
            var typeErrors = includedErrors.Where(e => e.message == "A named type is required in this context.").ToArray();
            typeErrors.Select(e => (e.startLine, e.startChar)).Should().BeEquivalentTo([(3, 19), (4, 39)]);

            // The including library reaches the same error objects; they still belong to Z.
            artifacts[including].ResultElmLibrary!.GetErrors().Should().OnlyContain(e => typeErrors.Contains(e));
        }

        [TestMethod]
        public void Errors_In_A_Library_With_A_Namespace_Name_Its_System()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library Ns.Lib2 version '3.0.0'

                define Y: 1 + 'a'
                """,
                "Could not resolve call to operator Add with signature (Integer, String).");

            library.identifier.system.Should().NotBeNullOrEmpty();
            library.GetErrors().Should().AllSatisfy(e =>
            {
                e.librarySystem.Should().Be(library.identifier.system);
                e.libraryId.Should().Be("Lib2");
                e.libraryVersion.Should().Be("3.0.0");
            });
        }

        [TestMethod]
        public void Expression_Locators_Span_From_The_First_Through_The_Last_Character()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library ExpressionLocatorTest version '1.0.0'

                define "Sum": 1 + 22
                """);

            var add = library.statements[0].expression.Should().BeOfType<Add>().Subject;
            add.locator.Should().Be("3:15-3:20");
            add.operand[0].locator.Should().Be("3:15");
            add.operand[1].locator.Should().Be("3:19-3:20");
        }

        [TestMethod]
        public void Literal_Component_Locators_Are_The_Exact_Token_Span()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library LiteralLocatorTest version '1.0.0'

                define "Date": @2013-01-02
                define "DateTime": @2013-01-02T12:30:45.123+01:00
                define "Time": @T12:30:45.1
                define "Hour With Zone": @2013-01-02T12Z
                """);

            var date = library.ShouldDefine<ExpressionDef>("Date").expression.Should().BeOfType<Date>().Subject;
            date.locator.Should().Be("3:16-3:26");
            date.year.locator.Should().Be("3:17-3:20");
            date.month.locator.Should().Be("3:22-3:23");
            date.day.locator.Should().Be("3:25-3:26");

            var dateTime = library.ShouldDefine<ExpressionDef>("DateTime").expression.Should().BeOfType<DateTime>().Subject;
            dateTime.locator.Should().Be("4:20-4:49");
            dateTime.year.locator.Should().Be("4:21-4:24");
            dateTime.month.locator.Should().Be("4:26-4:27");
            dateTime.day.locator.Should().Be("4:29-4:30");
            dateTime.hour.locator.Should().Be("4:32-4:33");
            dateTime.minute.locator.Should().Be("4:35-4:36");
            dateTime.second.locator.Should().Be("4:38-4:39");
            dateTime.millisecond.locator.Should().Be("4:41-4:43");
            dateTime.timezoneOffset.locator.Should().Be("4:44-4:49");

            var time = library.ShouldDefine<ExpressionDef>("Time").expression.Should().BeOfType<Time>().Subject;
            time.locator.Should().Be("5:16-5:27");
            time.hour.locator.Should().Be("5:18-5:19");
            time.minute.locator.Should().Be("5:21-5:22");
            time.second.locator.Should().Be("5:24-5:25");
            time.millisecond.locator.Should().Be("5:27");

            var withZone = library.ShouldDefine<ExpressionDef>("Hour With Zone").expression.Should().BeOfType<DateTime>().Subject;
            withZone.locator.Should().Be("6:26-6:40");
            withZone.hour.locator.Should().Be("6:38-6:39");
            withZone.timezoneOffset.locator.Should().Be("6:40");
        }

        [TestMethod]
        [DataRow("\n", DisplayName = "LF")]
        [DataRow("\r\n", DisplayName = "CRLF")]
        public void Locators_Of_Tokens_Spanning_Lines_End_On_The_Last_Line_Of_The_Token(string newline)
        {
            var library = CreateCqlToolkit().MakeLibrary(string.Join(newline,
                "library MultilineLocatorTest version '1.0.0'",
                "",
                "define \"Multiline String\": 'first",
                "second'",
                "define \"Split",
                "Name\": 1",
                "define \"Reference\": \"Split",
                "Name\""));

            var literal = library.ShouldDefine<ExpressionDef>("Multiline String").expression.Should().BeOfType<Literal>().Subject;
            literal.locator.Should().Be("3:28-4:7");

            var reference = library.ShouldDefine<ExpressionDef>("Reference").expression.Should().BeOfType<ExpressionRef>().Subject;
            reference.locator.Should().Be("7:21-8:5");
        }

        [TestMethod]
        public void An_Error_Takes_The_Locator_Of_Its_Node_Whichever_Is_Set_First()
        {
            var located = new Null().WithLocator("2:3-4:5").AddError("located first");
            var error = located.GetErrors().Should().ContainSingle().Subject;
            (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((2, 3, 4, 5));

            var errored = new Null().AddError("errored first");
            errored.GetErrors().Should().ContainSingle().Which.startLineSpecified.Should().BeFalse();
            errored.WithLocator("7:8");
            error = errored.GetErrors().Should().ContainSingle().Subject;
            (error.startLine, error.startChar, error.endLine, error.endChar).Should().Be((7, 8, 7, 8));
        }

        [TestMethod]
        public void An_Unresolved_Start_Or_End_Of_A_Timing_Phrase_Is_Reported_At_Its_Keyword()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library TimingKeyword version '1.0.0'

                define "Starts": 5 starts during Interval[1, 10]

                define "Includes End": Interval[1, 10] includes end 5
                """,
                "Could not resolve call to operator Start with signature (Integer).",
                "Could not resolve call to operator End with signature (Integer).");

            var errors = library.GetErrors();
            ShouldBeAt(errors, "*operator Start*", 3, 20, 3, 25);
            ShouldBeAt(errors, "*operator End*", 5, 49, 5, 51);
        }

        private static void ShouldBeAt(CqlToElmError[] errors, string messagePattern,
            int startLine, int startChar, int endLine, int endChar)
        {
            var error = errors.Should().ContainSingle(e => System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(messagePattern, e.message, false))
                              .Subject;
            (error.startLine, error.startChar, error.endLine, error.endChar)
                .Should().Be((startLine, startChar, endLine, endChar), because: error.message);
        }
    }
}
