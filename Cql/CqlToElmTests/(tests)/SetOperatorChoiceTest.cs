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

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// <c>union</c>, <c>intersect</c> and <c>except</c> over lists of different element types, as the Choice Types section
    /// of the developer's guide generalizes them: both operands are cast to a list of the choice of their element types,
    /// as the reference translator does; the result of a union is that choice, of an intersect the alternatives both
    /// operands have, and of an except the element type of the left operand.
    /// </summary>
    [TestClass]
    public class SetOperatorChoiceTest : Base
    {
        private static Expression Translate(string expression)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var result = library.statements.Single(s => s.name != "Patient").expression;
            result.GetErrors().Should().BeEmpty();
            return result;
        }

        // The warnings on an intersect that is always empty and an except that removes nothing, for the element types of
        // the operands as the message renders them.
        private static string IntersectWarning(string left, string right) =>
            $"The operands of intersect, lists of {left} and of {right}, have no type in common, so the result is always empty, apart from a null element both hold.";

        private static string ExceptWarning(string left, string right) =>
            $"The operands of except, lists of {left} and of {right}, have no type in common, so nothing but null elements can be removed from the left operand.";

        // An expression whose only diagnostic is the warning that its operands have no values in common.
        private static Expression TranslateWithWarning(string expression, string message)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var result = library.statements.Single(s => s.name != "Patient").expression;
            SingleWarning(library, message);
            return result;
        }

        // The library's only diagnostic: a semantic warning with this message.
        private static CqlToElmError SingleWarning(Library library, string message)
        {
            var warning = library.GetErrors().Should().ContainSingle().Subject;
            warning.errorSeverity.Should().Be(ErrorSeverity.warning);
            warning.errorType.Should().Be(ErrorType.semantic);
            warning.message.Should().Be(message);
            return warning;
        }

        // The set operator carries one warning, located at the operator, and the library has no error.
        private static void ShouldWarnAt(Library library, Expression setOperator, string message)
        {
            var warning = SingleWarning(library, message);
            setOperator.GetErrors().Should().ContainSingle().Which.Should().BeSameAs(warning);
            $"{warning.startLine}:{warning.startChar}-{warning.endLine}:{warning.endChar}".Should().Be(setOperator.locator);
        }

        private static Library FhirLibrary(string body) =>
            CreateCqlToolkit(AmbiguousTypeBehavior: AmbiguousTypeBehavior.PreferModel)
                .AddFHIRHelpers()
                .MakeLibrary($"""
                    library SetOperatorChoice version '1.0.0'
                    using FHIR version '4.0.1'
                    include FHIRHelpers version '4.0.1'
                    context Patient
                    {body}
                    """);

        private static NamedTypeSpecifier Fhir(string name) => new System.Xml.XmlQualifiedName($"{{http://hl7.org/fhir}}{name}").ToNamedType();

        private static ChoiceTypeSpecifier Choice(params TypeSpecifier[] alternatives) => new(alternatives);

        private static object?[] Evaluate(Expression expression) =>
            Run<IEnumerable>(expression, CreateTempLibrary())!.Cast<object?>().ToArray();

        // A narrowed result is the set operator with each of its elements cast to the narrower type.
        private static Expression Narrowed(Expression result)
        {
            var query = result.Should().BeOfType<Query>().Subject;
            var element = ((ListTypeSpecifier)result.resultTypeSpecifier).elementType;
            query.@return.expression.Should().BeOfType<As>().Which.resultTypeSpecifier.Should().Be(element);
            return query.source.Should().ContainSingle().Subject.expression;
        }

        // Both operands are cast to the list type the operator is typed by.
        private static void ShouldCastBothOperandsTo(Expression setOperator, TypeSpecifier listType)
        {
            var operands = ((NaryExpression)setOperator).operand;
            operands.Should().HaveCount(2);
            foreach (var operand in operands)
            {
                var cast = operand.Should().BeOfType<As>().Subject;
                cast.asTypeSpecifier.Should().Be(listType);
                cast.resultTypeSpecifier.Should().Be(listType);
            }
        }

        [TestMethod]
        public void Union_Of_Lists_Without_A_Conversion_Is_A_List_Of_The_Choice()
        {
            var union = Translate("{1, 2} union {'a', 'b'}").Should().BeOfType<Union>().Subject;

            var expected = Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType();
            union.resultTypeSpecifier.Should().Be(expected);
            ShouldCastBothOperandsTo(union, expected);
            Evaluate(union).Should().BeEquivalentTo(new object?[] { 1, 2, "a", "b" });
        }

        [TestMethod]
        public void Union_With_The_Pipe_Operator_Is_A_List_Of_The_Choice()
        {
            var union = Translate("{1} | {'a'}").Should().BeOfType<Union>().Subject;

            union.resultTypeSpecifier.Should().Be(Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType());
        }

        [TestMethod]
        public void Union_Of_Lists_With_A_Conversion_Converts()
        {
            var union = Translate("{1, 2} union {3.0, 4.0}").Should().BeOfType<Union>().Subject;

            union.resultTypeSpecifier.Should().Be(SystemTypes.DecimalType.ToListType());
            union.operand.Should().NotContain(operand => operand is As);
        }

        [TestMethod]
        public void Union_Of_Lists_Of_One_Type_Is_A_List_Of_That_Type()
        {
            var union = Translate("{1} union {2}").Should().BeOfType<Union>().Subject;

            union.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType.ToListType());
            union.operand.Should().NotContain(operand => operand is As);
        }

        [TestMethod]
        public void Union_With_An_Untyped_List_Is_Not_Cast()
        {
            var union = Translate("{1} union {}").Should().BeOfType<Union>().Subject;

            union.operand.Should().NotContain(operand => operand is As);
        }

        [TestMethod]
        public void Union_Of_Unions_Is_A_Flat_Choice()
        {
            var union = Translate("({1} union {'a'}) union ({true} union {@2020-01-01})").Should().BeOfType<Union>().Subject;

            var expected = Choice(SystemTypes.IntegerType, SystemTypes.StringType, SystemTypes.BooleanType, SystemTypes.DateType).ToListType();
            union.resultTypeSpecifier.Should().Be(expected);
            ShouldCastBothOperandsTo(union, expected);
            Evaluate(union).Should().HaveCount(4);
        }

        [TestMethod]
        [DataRow("({1} union {'a'}) union {2}")]
        [DataRow("{2} union ({1} union {'a'})")]
        public void Union_Of_A_Choice_And_One_Of_Its_Alternatives_Is_The_Choice_Without_Duplicates(string expression)
        {
            var union = Translate(expression).Should().BeOfType<Union>().Subject;

            var expected = Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType();
            union.resultTypeSpecifier.Should().Be(expected);
            // The reference translator casts the operand that already has the choice type as well.
            ShouldCastBothOperandsTo(union, expected);
            Evaluate(union).Should().BeEquivalentTo(new object?[] { 1, "a", 2 });
        }

        [TestMethod]
        public void Union_Of_Retrieves_Of_Different_Types_Is_A_List_Of_The_Choice()
        {
            var library = FhirLibrary("""define "X": [Condition] union [Procedure]""");
            var union = library.statements.Single(s => s.name == "X").expression.Should().BeOfType<Union>().Subject;

            union.GetErrors().Should().BeEmpty();
            var expected = Choice(Fhir("Condition"), Fhir("Procedure")).ToListType();
            union.resultTypeSpecifier.Should().Be(expected);
            ShouldCastBothOperandsTo(union, expected);
        }

        [TestMethod]
        public void Intersect_Of_Lists_Without_Common_Types_Keeps_The_Choice()
        {
            var intersect = TranslateWithWarning("{1, 2} intersect {'a', 'b'}",
                    IntersectWarning("Integer", "String"))
                .Should().BeOfType<Intersect>().Subject;

            var expected = Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType();
            intersect.resultTypeSpecifier.Should().Be(expected);
            ShouldCastBothOperandsTo(intersect, expected);
            Evaluate(intersect).Should().BeEmpty();
        }

        [TestMethod]
        public void Set_Operators_Over_Lists_Without_Common_Types_Match_Only_Null_Elements()
        {
            // Null elements are considered equal for intersect and except, whatever the element types.
            var intersect = TranslateWithWarning("{1, null} intersect {'a', null}",
                IntersectWarning("Integer", "String"));
            Evaluate(intersect).Should().Equal([null]);

            var except = TranslateWithWarning("{1, null} except {'a', null}",
                ExceptWarning("Integer", "String"));
            Evaluate(except).Should().Equal([1]);
        }

        [TestMethod]
        public void Intersect_Of_Lists_Without_Common_Types_Warns_At_The_Intersect()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("{1, 2} intersect {'a', 'b'}");
            var intersect = library.statements.Single(s => s.name != "Patient").expression.Should().BeOfType<Intersect>().Subject;

            ShouldWarnAt(library, intersect,
                IntersectWarning("Integer", "String"));
        }

        [TestMethod]
        public void Intersect_Of_Retrieves_Of_Different_Types_Warns_And_Keeps_The_Choice()
        {
            var library = FhirLibrary("""define "X": [Encounter] intersect [Observation]""");
            var intersect = library.statements.Single(s => s.name == "X").expression.Should().BeOfType<Intersect>().Subject;

            ShouldWarnAt(library, intersect,
                IntersectWarning("{http://hl7.org/fhir}Encounter", "{http://hl7.org/fhir}Observation"));
            intersect.locator.Should().Be("5:13-5:47");
            // The ELM is the one the reference translator writes: the intersect of both operands cast to the choice.
            var expected = Choice(Fhir("Encounter"), Fhir("Observation")).ToListType();
            intersect.resultTypeSpecifier.Should().Be(expected);
            ShouldCastBothOperandsTo(intersect, expected);
            intersect.operand.Select(operand => ((As)operand).operand).Should().AllBeOfType<Retrieve>();
        }

        [TestMethod]
        [DataRow("{1} intersect {1.0}")]
        [DataRow("({1} union {'a'}) intersect {1.0}")]
        [DataRow("({1} union {'a'}) intersect {'a'}")]
        [DataRow("{'a'} intersect ({1} union {'a'})")]
        [DataRow("({1} union {'a'}) intersect ({'a'} union {true})")]
        [DataRow("{1} intersect {}")]
        [DataRow("({1} union {'a'}) except {'a'}")]
        [DataRow("({1} union {'a'}) except {1.0}")]
        public void Set_Operator_Whose_Operands_May_Share_Values_Does_Not_Warn(string expression) =>
            Translate(expression);

        [TestMethod]
        public void Set_Operators_Over_Lists_Of_Lists_Whose_Elements_Cannot_Be_Equal_Warn()
        {
            // List equality requires elements of the same type (Equal, in the reference), so a list of Integer never
            // equals a list of String. The result is not evaluated: the runtime finds two empty lists of different
            // element types equal, against that rule.
            TranslateWithWarning("{List<Integer>{}} intersect {List<String>{}}", IntersectWarning("List<Integer>", "List<String>"));
            TranslateWithWarning("{List<Integer>{}} except {List<String>{}}", ExceptWarning("List<Integer>", "List<String>"));
        }

        [TestMethod]
        [DataRow("{ {1} } intersect { ({1} union {'a'}) except {'a'} }", 1)]
        [DataRow("{ ({1} union {'a'}) except {'a'} } intersect { {1} }", 1)]
        [DataRow("{List<Choice<Integer, String>>{'a'}} intersect {List<Choice<String, Boolean>>{'a'}}", 1)]
        [DataRow("{List<Choice<Integer, String>>{'a'}} except {List<Choice<String, Boolean>>{'a'}}", 0)]
        [DataRow("{ {1} } intersect { {1.0} }", 1)]
        public void Set_Operators_Over_Lists_Of_Lists_Whose_Elements_May_Be_Equal_Do_Not_Warn(string expression, int count) =>
            Evaluate(Translate(expression)).Should().HaveCount(count);

        [TestMethod]
        public void Intersect_Is_Not_Narrowed_When_Alternatives_Are_Lists_Whose_Elements_May_Be_Equal()
        {
            var intersect = Translate("({ {1} } union {true}) intersect ({ ({1} union {'a'}) except {'a'} } union {true})")
                .Should().BeOfType<Intersect>().Subject;

            intersect.resultTypeSpecifier.Should().Be(
                Choice(SystemTypes.IntegerType.ToListType(), SystemTypes.BooleanType, Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType()).ToListType(),
                "the list {1} may be in both operands");
            Evaluate(intersect).Should().HaveCount(2);
        }

        [TestMethod]
        public void Intersect_Is_Narrowed_When_Alternatives_Are_Lists_Whose_Elements_Cannot_Be_Equal()
        {
            var result = Translate("({List<Integer>{}} union {true}) intersect ({List<String>{}} union {true})");

            result.resultTypeSpecifier.Should().Be(SystemTypes.BooleanType.ToListType());
            Narrowed(result).Should().BeOfType<Intersect>();
        }

        [TestMethod]
        [DataRow("{Tuple{a: 1}} intersect {Tuple{a: 1.0}}", "Tuple { a Integer }", "Tuple { a Decimal }")]
        [DataRow("{Code{code: 'a'}} intersect {'a'}", "Code", "String")]
        public void Intersect_Of_Lists_Of_Types_That_Cannot_Be_Equal_Warns_And_Is_Empty(string expression, string left, string right)
        {
            var intersect = TranslateWithWarning(expression,
                IntersectWarning(left, right));
            Evaluate(intersect).Should().BeEmpty();
        }

        [TestMethod]
        public void Union_Of_Lists_Without_Common_Types_Does_Not_Warn() =>
            Translate("{1} union {'a'}");

        [TestMethod]
        [DataRow("""define "X": [Condition] intersect { First([Encounter]) as FHIR.DomainResource }""")]
        [DataRow("""define "X": ([Condition] union [Encounter]) intersect { First([Encounter]) as FHIR.DomainResource }""")]
        [DataRow("""define "X": ([Condition] union [Encounter]) intersect [Encounter]""")]
        [DataRow("""define "X": [Encounter] except ([Condition] union [Encounter])""")]
        public void Set_Operator_On_Fhir_Types_That_May_Share_Values_Does_Not_Warn(string definition)
        {
            var library = FhirLibrary(definition);

            library.GetErrors().Should().BeEmpty();
        }

        [TestMethod]
        [DataRow("intersect")]
        [DataRow("except")]
        public void Set_Operator_On_Two_Profiles_Of_One_Resource_Does_Not_Warn(string setOperator)
        {
            var library = CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600])
                .MakeLibrary($"""
                    library SetOperatorChoice version '1.0.0'
                    using QICore version '6.0.0'
                    context Patient
                    define "X": [ConditionEncounterDiagnosis] {setOperator} [ConditionProblemsHealthConcerns]
                    """);

            library.GetErrors().Should().BeEmpty("a Condition may be in both operands");
        }

        [TestMethod]
        public void Intersect_Is_Narrowed_To_The_Common_Type()
        {
            var result = Translate("({1} union {'a'}) intersect ({'a'} union {true})");

            result.resultTypeSpecifier.Should().Be(SystemTypes.StringType.ToListType());
            var intersect = Narrowed(result).Should().BeOfType<Intersect>().Subject;
            var choice = Choice(SystemTypes.IntegerType, SystemTypes.StringType, SystemTypes.BooleanType).ToListType();
            intersect.resultTypeSpecifier.Should().Be(choice);
            ShouldCastBothOperandsTo(intersect, choice);
            Evaluate(result).Should().BeEquivalentTo(new object?[] { "a" });
        }

        [TestMethod]
        public void Intersect_Is_Narrowed_To_The_Choice_Of_The_Common_Types()
        {
            var result = Translate("({1} union {'a'} union {true}) intersect ({'a'} union {true} union {@2020-01-01})");

            result.resultTypeSpecifier.Should().Be(Choice(SystemTypes.StringType, SystemTypes.BooleanType).ToListType());
            Narrowed(result).Should().BeOfType<Intersect>();
            Evaluate(result).Should().BeEquivalentTo(new object?[] { "a", true });
        }

        [TestMethod]
        public void Intersect_Is_Not_Narrowed_When_An_Alternative_Converts_Implicitly_To_One_Of_The_Other_Side()
        {
            var intersect = Translate("({1} union {'a'}) intersect ({1.0} union {'a'})").Should().BeOfType<Intersect>().Subject;

            intersect.resultTypeSpecifier.Should().Be(Choice(SystemTypes.IntegerType, SystemTypes.StringType, SystemTypes.DecimalType).ToListType(),
                "the Integer 1 equals the Decimal 1.0");
        }

        [TestMethod]
        public void Intersect_Is_Not_Narrowed_When_An_Alternative_Is_A_Subtype_Of_The_Other_Side()
        {
            var library = FhirLibrary("""
                define "X": ([Condition] union {'x'}) intersect ({ First([Encounter]) as FHIR.DomainResource } union {'x'})
                """);
            var intersect = library.statements.Single(s => s.name == "X").expression.Should().BeOfType<Intersect>().Subject;

            intersect.GetErrors().Should().BeEmpty();
            intersect.resultTypeSpecifier.Should().Be(Choice(Fhir("Condition"), SystemTypes.StringType, Fhir("DomainResource")).ToListType(),
                "a Condition may be among the DomainResources the right operand holds");
        }

        [TestMethod]
        public void Intersect_Is_Not_Narrowed_When_Alternatives_Are_Profiles_Of_One_Resource()
        {
            var library = CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600])
                .MakeLibrary("""
                    library SetOperatorChoice version '1.0.0'
                    using QICore version '6.0.0'
                    context Patient
                    define "X": ([ConditionEncounterDiagnosis] union {'x'}) intersect ([ConditionProblemsHealthConcerns] union {'x'})
                    """);
            var intersect = library.statements.Single(s => s.name == "X").expression.Should().BeOfType<Intersect>().Subject;

            intersect.GetErrors().Should().BeEmpty();
            // Both profiles are written as their FHIR resource; a Condition may be on both sides.
            intersect.resultTypeSpecifier.Should().Be(Choice(Fhir("Condition"), SystemTypes.StringType, Fhir("Condition")).ToListType());
        }

        [TestMethod]
        public void Union_Of_Two_Profiles_Of_One_Resource_Is_A_List_Of_The_Choice_Of_Both()
        {
            var library = CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600])
                .MakeLibrary("""
                    library SetOperatorChoice version '1.0.0'
                    using QICore version '6.0.0'
                    context Patient
                    define "X": [ConditionEncounterDiagnosis] union [ConditionProblemsHealthConcerns]
                    """);
            var union = library.statements.Single(s => s.name == "X").expression.Should().BeOfType<Union>().Subject;

            union.GetErrors().Should().BeEmpty();
            var expected = Choice(Fhir("Condition"), Fhir("Condition")).ToListType();
            union.resultTypeSpecifier.Should().Be(expected);
            ShouldCastBothOperandsTo(union, expected);
        }

        [TestMethod]
        public void Except_Has_The_Type_Of_The_Left_Operand()
        {
            var result = TranslateWithWarning("{1, 2} except {'a'}",
                ExceptWarning("Integer", "String"));

            result.resultTypeSpecifier.Should().Be(SystemTypes.IntegerType.ToListType());
            var except = Narrowed(result).Should().BeOfType<Except>().Subject;
            var choice = Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType();
            except.resultTypeSpecifier.Should().Be(choice);
            ShouldCastBothOperandsTo(except, choice);
            Evaluate(result).Should().BeEquivalentTo(new object?[] { 1, 2 });
        }

        [TestMethod]
        public void Except_Of_A_Choice_Keeps_The_Choice()
        {
            var except = Translate("({1} union {'a'}) except {'a'}").Should().BeOfType<Except>().Subject;

            var choice = Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType();
            except.resultTypeSpecifier.Should().Be(choice);
            ShouldCastBothOperandsTo(except, choice);
            Evaluate(except).Should().BeEquivalentTo(new object?[] { 1 });
        }

        [TestMethod]
        public void Except_Of_A_Choice_And_Another_Type_Is_Narrowed_To_The_Choice()
        {
            var result = TranslateWithWarning("({1} union {'a'}) except {true}",
                ExceptWarning("Choice<Integer, String>", "Boolean"));

            result.resultTypeSpecifier.Should().Be(Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType());
            Narrowed(result).Should().BeOfType<Except>();
            Evaluate(result).Should().BeEquivalentTo(new object?[] { 1, "a" });
        }

        [TestMethod]
        public void Except_Of_Retrieves_Of_Different_Types_Warns_At_The_Except()
        {
            var library = FhirLibrary("""define "X": [Encounter] except [Observation]""");
            var result = library.statements.Single(s => s.name == "X").expression;

            result.resultTypeSpecifier.Should().Be(Fhir("Encounter").ToListType());
            var except = Narrowed(result).Should().BeOfType<Except>().Subject;
            ShouldWarnAt(library, except,
                ExceptWarning("{http://hl7.org/fhir}Encounter", "{http://hl7.org/fhir}Observation"));
            ShouldCastBothOperandsTo(except, Choice(Fhir("Encounter"), Fhir("Observation")).ToListType());
        }
    }
}
