/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.CqlToElm.Test
{
    using Bundle = Hl7.Fhir.Model.Bundle;
    using Encounter = Hl7.Fhir.Model.Encounter;

    /// <summary>
    /// An element of the value being sorted, named in a <c>sort by</c> item, is written as the reference translator
    /// writes it: a bare name as a <c>ByColumn</c>, and a name inside a larger expression as an <c>IdentifierRef</c>,
    /// the ELM for "an attribute in an unambiguous iteration scope such as Sort". An element that a profiled model maps
    /// onto the value of a primitive (target <c>%value.value</c>) is a <c>ByExpression</c> reading that value, and so is a
    /// bare name when the sorted value is of a choice type. The sorts of these shapes are also compiled and evaluated,
    /// ascending and descending.
    /// </summary>
    [TestClass]
    public class SortByNameTest : Base
    {
        private const string FhirUri = "http://hl7.org/fhir";

        private static readonly string[] Directions = ["asc", "desc"];

        private static Library Translate(CqlToolkit toolkit, string header, string definitions) => toolkit.MakeLibrary($"""
            library SortByName version '1.0.0'
            {header}
            {definitions}
            """);

        private static SortByItem SortItem(Library library) =>
            library.ShouldDefine<ExpressionDef>("Sorted").expression.Should().BeOfType<Query>().Subject
                .sort.by.Should().ContainSingle().Subject;

        private static object? Evaluate(CqlToolkit toolkit, Library library, string definition, CqlContext? context = null)
        {
            using var invoker = toolkit.CreateLibrarySetInvoker();
            return invoker.InvokeLibraryDefinition(context ?? FhirCqlContext.ForBundle(), library.VersionedLibraryIdentifier!, definition);
        }

        private static SortDirection Direction(string direction) => Enum.Parse<SortDirection>(direction);

        private static T[] InDirection<T>(string direction, params T[] ascending) =>
            direction == "asc" ? ascending : ascending.Reverse().ToArray();

        // Where a function of the same name is defined, with or without operands, it does not hide the element.
        [DataTestMethod]
        [DataRow("define function F(x Integer): x", "F")]
        [DataRow("define function Z(): 1", "Z")]
        [DataRow("", "F")]
        [DataRow("", "Length")]
        public void A_Bare_Element_Name_Sorts_By_Its_Column(string functions, string name)
        {
            foreach (var direction in Directions)
            {
                var toolkit = CreateCqlToolkit();
                var library = Translate(toolkit, "", $$"""
                    {{functions}}
                    define "Sorted": ({ Tuple { {{name}}: 2 }, Tuple { {{name}}: 1 }, Tuple { {{name}}: 3 } }) X sort by {{name}} {{direction}}
                    define "Keys": "Sorted" S return all S.{{name}}
                    """);

                var column = SortItem(library).Should().BeOfType<ByColumn>().Subject;
                column.path.Should().Be(name);
                column.direction.Should().Be(Direction(direction));
                column.Should().HaveType(SystemTypes.IntegerType);

                Evaluate(toolkit, library, "Keys").Should().BeAssignableTo<IEnumerable<int?>>()
                    .Which.Should().Equal(InDirection<int?>(direction, 1, 2, 3));
            }
        }

        [TestMethod]
        public void A_Bare_Interval_Boundary_Sorts_By_Its_Column()
        {
            foreach (var direction in Directions)
            {
                var toolkit = CreateCqlToolkit();
                var library = Translate(toolkit, "", $$"""
                    define "Sorted": ({ Interval[2, 3], Interval[1, 5], Interval[3, 4] }) X sort by low {{direction}}
                    define "Keys": "Sorted" S return all S.low
                    """);

                var column = SortItem(library).Should().BeOfType<ByColumn>().Subject;
                column.path.Should().Be("low");
                column.Should().HaveType(SystemTypes.IntegerType);

                Evaluate(toolkit, library, "Keys").Should().BeAssignableTo<IEnumerable<int?>>()
                    .Which.Should().Equal(InDirection<int?>(direction, 1, 2, 3));
            }
        }

        // A function named like the element does not hide it.
        [DataTestMethod]
        [DataRow("define function id(x Integer): x")]
        [DataRow("")]
        public void A_Bare_Element_Name_Of_A_FHIR_Resource_Sorts_By_Its_Column(string functions)
        {
            var bundle = new Bundle { Type = Bundle.BundleType.Collection };
            foreach (var id in new[] { "b", "a", "c" })
                bundle.Entry.Add(new() { Resource = new Encounter { Id = id, Status = Encounter.EncounterStatus.Finished } });

            foreach (var direction in Directions)
            {
                var toolkit = CreateCqlToolkit();
                var library = Translate(toolkit, "using FHIR version '4.0.1'", $"""
                    {functions}
                    define "Sorted": [Encounter] E sort by id {direction}
                    """);

                var column = SortItem(library).Should().BeOfType<ByColumn>().Subject;
                column.path.Should().Be("id");
                column.Should().HaveType(new NamedTypeSpecifier(FhirUri, "id"));

                Evaluate(toolkit, library, "Sorted", FhirCqlContext.ForBundle(bundle)).Should().BeAssignableTo<IEnumerable<Encounter>>()
                    .Which.Select(e => e.Id).Should().Equal(InDirection(direction, "a", "b", "c"));
            }
        }

        [TestMethod]
        public void A_Bare_Element_Name_Of_A_Choice_Sorts_By_Expression()
        {
            var bundle = new Bundle { Type = Bundle.BundleType.Collection };
            bundle.Entry.Add(new() { Resource = new Encounter { Id = "b", Status = Encounter.EncounterStatus.Finished } });
            bundle.Entry.Add(new() { Resource = new Hl7.Fhir.Model.Condition { Id = "c" } });
            bundle.Entry.Add(new() { Resource = new Encounter { Id = "a", Status = Encounter.EncounterStatus.Finished } });

            foreach (var direction in Directions)
            {
                var toolkit = CreateCqlToolkit();
                var library = Translate(toolkit, "using FHIR version '4.0.1'", $"""
                    define "Sorted": ([Encounter] union [Condition]) X sort by id {direction}
                    """);

                var element = SortItem(library).Should().BeOfType<ByExpression>().Subject
                    .expression.Should().BeOfType<IdentifierRef>().Subject;
                element.name.Should().Be("id");

                Evaluate(toolkit, library, "Sorted", FhirCqlContext.ForBundle(bundle)).Should().BeAssignableTo<IEnumerable<object>>()
                    .Which.Cast<Hl7.Fhir.Model.Resource>().Select(r => r.Id).Should().Equal(InDirection(direction, "a", "b", "c"));
            }
        }

        [TestMethod]
        public void A_Bare_Element_Name_Of_A_Choice_Of_Tuples_Sorts_By_Expression()
        {
            foreach (var direction in Directions)
            {
                var toolkit = CreateCqlToolkit();
                var library = Translate(toolkit, "", $$"""
                    define "Sorted": (({ Tuple { a: 2, b: 1 } }) union ({ Tuple { a: 1, c: 'x' } }) union ({ Tuple { a: 3, b: 2 } })) X sort by a {{direction}}
                    define "Keys": "Sorted" S return all S.a
                    """);

                SortItem(library).Should().BeOfType<ByExpression>().Which.expression.Should().BeOfType<IdentifierRef>();

                Evaluate(toolkit, library, "Keys").Should().BeAssignableTo<IEnumerable<int?>>()
                    .Which.Should().Equal(InDirection<int?>(direction, 1, 2, 3));
            }
        }

        // Under QICore, Encounter.status has the target %value.value: the item reads the value of the primitive, from an
        // untyped IdentifierRef.
        [TestMethod]
        public void A_Bare_Element_Name_With_A_Value_Target_Sorts_By_The_Value_It_Reads()
        {
            // The backend orders these codes by the order of their enumeration, not as the strings QICore declares
            // them to be; the statuses are chosen so that both orders agree, which keeps this test about the shape the
            // translator writes and the sort the backend runs on it.
            var bundle = new Bundle { Type = Bundle.BundleType.Collection };
            foreach (var (id, status) in new[]
                     {
                         ("o", Encounter.EncounterStatus.Onleave),
                         ("a", Encounter.EncounterStatus.Arrived),
                         ("i", Encounter.EncounterStatus.InProgress),
                     })
                bundle.Entry.Add(new() { Resource = new Encounter { Id = id, Status = status } });

            foreach (var direction in Directions)
            {
                var toolkit = CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600]);
                var library = Translate(toolkit, "using QICore version '6.0.0'", $"""
                    define "Sorted": [Encounter] E sort by status {direction}
                    """);

                var value = SortItem(library).Should().BeOfType<ByExpression>().Subject
                    .expression.Should().BeOfType<Property>().Subject;
                value.path.Should().Be("value");
                value.Should().HaveType(new NamedTypeSpecifier(FhirUri, "EncounterStatus"));
                var element = value.source.Should().BeOfType<IdentifierRef>().Subject;
                element.name.Should().Be("status");
                element.resultTypeSpecifier.Should().BeNull();
                element.resultTypeName.Should().BeNull();

                Evaluate(toolkit, library, "Sorted", FhirCqlContext.ForBundle(bundle)).Should().BeAssignableTo<IEnumerable<Encounter>>()
                    .Which.Select(e => e.Id).Should().Equal(InDirection(direction, "a", "i", "o"));
            }
        }

        // A fluent call on an element, and a system operator over an element.
        [DataTestMethod]
        [DataRow("a.F()", true)]
        [DataRow("Abs(a)", false)]
        public void An_Element_Name_In_A_Sort_Expression_Is_An_IdentifierRef(string sortExpression, bool callsF)
        {
            foreach (var direction in Directions)
            {
                var toolkit = CreateCqlToolkit();
                var library = Translate(toolkit, "", $$"""
                    define fluent function F(x Integer): -x
                    define "Sorted": ({ Tuple { a: 2 }, Tuple { a: -1 }, Tuple { a: -3 } }) X sort by {{sortExpression}} {{direction}}
                    define "Keys": "Sorted" S return all S.a
                    """);

                var by = SortItem(library).Should().BeOfType<ByExpression>().Subject;
                by.direction.Should().Be(Direction(direction));
                var operands = !callsF
                    ? new[] { by.expression.Should().BeOfType<Abs>().Subject.operand }
                    : by.expression.Should().BeOfType<FunctionRef>().Which.operand;
                var element = operands.Should().ContainSingle().Which.Should().BeOfType<IdentifierRef>().Subject;
                element.name.Should().Be("a");
                element.Should().HaveType(SystemTypes.IntegerType);

                // F negates, so its ascending order is the descending order of a; Abs orders by distance from 0.
                int?[] ascending = !callsF ? [-1, 2, -3] : [2, -1, -3];
                Evaluate(toolkit, library, "Keys").Should().BeAssignableTo<IEnumerable<int?>>()
                    .Which.Should().Equal(InDirection(direction, ascending));
            }
        }

        [TestMethod]
        public void A_List_Element_With_A_Value_Target_In_A_Sort_Expression_Is_A_Query_Over_An_IdentifierRef()
        {
            var bundle = new Bundle { Type = Bundle.BundleType.Collection };
            foreach (var (id, count) in new[] { ("two", 2), ("none", 0), ("one", 1) })
                bundle.Entry.Add(new()
                {
                    Resource = new Hl7.Fhir.Model.CarePlan
                    {
                        Id = id,
                        InstantiatesCanonical = Enumerable.Range(0, count).Select(i => $"http://example.org/plan/{i}").ToList(),
                    },
                });

            foreach (var direction in Directions)
            {
                var toolkit = CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.USCore610, CqlModel.QICore600]);
                var library = Translate(toolkit, "using QICore version '6.0.0'", $"""
                    define "Sorted": [CarePlan] C sort by Count(instantiatesCanonical) {direction}
                    """);

                var count = SortItem(library).Should().BeOfType<ByExpression>().Subject.expression.Should().BeOfType<Count>().Subject;
                var query = count.source.Should().BeOfType<Query>().Subject;
                var element = query.source.Should().ContainSingle().Subject.expression.Should().BeOfType<IdentifierRef>().Subject;
                element.name.Should().Be("instantiatesCanonical");
                element.resultTypeSpecifier.Should().BeNull();
                query.@return.expression.Should().BeOfType<Property>().Which.path.Should().Be("value");

                Evaluate(toolkit, library, "Sorted", FhirCqlContext.ForBundle(bundle)).Should().BeAssignableTo<IEnumerable<Hl7.Fhir.Model.CarePlan>>()
                    .Which.Select(c => c.Id).Should().Equal(InDirection(direction, "none", "one", "two"));
            }
        }

        [TestMethod]
        public void The_Sorted_Element_Itself_Is_Still_Sorted_By_Expression()
        {
            var library = Translate(CreateCqlToolkit(), "", """
                define fluent function F(x Integer): -x
                define "Sorted": ({ 3, 1, 2 }) X sort by F()
                """);

            var call = SortItem(library).Should().BeOfType<ByExpression>().Subject.expression.Should().BeOfType<FunctionRef>().Subject;
            call.operand.Should().ContainSingle().Which.Should().BeOfType<IdentifierRef>().Which.name.Should().Be("$this");
        }
    }
}
