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
            var intersect = Translate("{1, 2} intersect {'a', 'b'}").Should().BeOfType<Intersect>().Subject;

            var expected = Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType();
            intersect.resultTypeSpecifier.Should().Be(expected);
            ShouldCastBothOperandsTo(intersect, expected);
            Evaluate(intersect).Should().BeEmpty();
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
            var result = Translate("{1, 2} except {'a'}");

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
            var result = Translate("({1} union {'a'}) except {true}");

            result.resultTypeSpecifier.Should().Be(Choice(SystemTypes.IntegerType, SystemTypes.StringType).ToListType());
            Narrowed(result).Should().BeOfType<Except>();
            Evaluate(result).Should().BeEquivalentTo(new object?[] { 1, "a" });
        }
    }
}
