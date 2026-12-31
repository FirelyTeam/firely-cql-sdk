/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// A tuple or a list equals itself when each of its elements is known to equal itself.
    /// </summary>
    [TestClass]
    public class SelfEqualityTest : Base
    {
        private const string Unknown = "null";
        private const string Known = "True";

        [TestMethod]
        [DataRow("Interval[1, null)", Unknown, Unknown)]
        [DataRow("Interval(null, 5]", Unknown, Unknown)]
        [DataRow("Interval[@2020-01-01, null)", Unknown, Unknown)]
        [DataRow("Interval[DateTime(2020, 1, 1), null)", Unknown, Unknown)]
        [DataRow("Interval(maximum Integer, null]", Unknown, Unknown)]
        [DataRow("Ratio { numerator: 1 'mg', denominator: null as Quantity }", Unknown, Unknown)]
        [DataRow("days between DateTime(2014, 1, 15) and DateTime(2014, 2)", Unknown, Unknown)]
        [DataRow("days between @2014-01-01 and @2014-01-06", Known, Known)]
        [DataRow("Interval[1, null]", Known, Known)]
        [DataRow("Interval[1, 2]", Known, Known)]
        [DataRow("Interval[1, 5)", Known, Known)]
        [DataRow("Interval[@2020-01-01, @2021-01-01)", Known, Known)]
        [DataRow("1 'mg':2 'mg'", Known, Known)]
        [DataRow("@2020", Known, Known)]
        [DataRow("DateTime(2020)", Known, Known)]
        [DataRow("1 'mg'", Known, Known)]
        [DataRow("Code { code: 'c', system: 's' }", Known, Known)]
        [DataRow("Concept { codes: { Code { code: 'c', system: 's' } } }", Known, Known)]
        [DataRow("{ null as Integer }", Known, Known)]
        [DataRow("Tuple { b: null as Integer }", Known, Known)]
        [DataRow("null as Integer", Unknown, Known)]
        [DataRow("null as Interval<Integer>", Unknown, Known)]
        public void Equality_FollowsThatOfTheElement(string value, string equal, string equalAsElement)
        {
            var isNull = value.StartsWith("null", StringComparison.Ordinal);
            var (distinct, common, remaining) = equalAsElement == Known ? ("1", "1", "0") : ("2", "0", "1");
            var distinctValues = equal == Known ? "1" : "2";

            (string Expression, string Expected)[] cases =
            [
                ("X = X", equal),
                ($"X = ({value})", equal),
                ($"Tuple {{ a: X }} = Tuple {{ a: {value} }}", equalAsElement),
                ("Tuple { a: X } = Tuple { a: X }", equalAsElement),
                ("Tuple { a: X as Any } = Tuple { a: X as Any }", equalAsElement),
                ("Tuple { a: X, b: 2, c: 3, d: 4, e: 5, f: 6, g: 7, h: X } = Tuple { a: X, b: 2, c: 3, d: 4, e: 5, f: 6, g: 7, h: X }", equalAsElement),
                ($"{{ X }} = {{ {value} }}", equalAsElement),
                ("L = L", equalAsElement),
                ("{ L } = { L }", equalAsElement),
                ("Tuple { a: L } = Tuple { a: L }", equalAsElement),
                ("{ Tuple { a: X } } = { Tuple { a: X } }", equalAsElement),
                ("Count(distinct { X, X })", isNull ? "0" : distinctValues),
                ("Count(distinct { Tuple { a: X }, Tuple { a: X } })", distinct),
                ("Count(distinct { L, L })", distinct),
                ("Count({ Tuple { a: X } } union { Tuple { a: X } })", distinct),
                ("Count({ Tuple { a: X } } intersect { Tuple { a: X } })", common),
                ("Count({ Tuple { a: X } } except { Tuple { a: X } })", remaining),
                ("Tuple { a: X } in { Tuple { a: X } }", equalAsElement == Known ? "True" : "False"),
                ("{ Tuple { a: X } } includes { Tuple { a: X } }", equalAsElement == Known ? "True" : "False"),
                ("IndexOf({ Tuple { a: X } }, Tuple { a: X })", equalAsElement == Known ? "0" : "-1"),
                ("Count(({ 1, 2 }) I return Tuple { a: X })", distinct),
                ("Count(({ 1, 2 }) I return all Tuple { a: X })", "2"),
                ("Tuple { a: X } ~ Tuple { a: X }", value.StartsWith("Ratio", StringComparison.Ordinal) || value.Contains("DateTime(2014", StringComparison.Ordinal) ? "False" : "True"),
            ];

            var definitions = string.Join(Environment.NewLine, cases.Select((c, i) => $"define \"Case {i}\": {c.Expression}"));
            var library = CreateCqlToolkit().MakeLibrary($$"""
                library SelfEqualityTest version '1.0.0'

                define X: {{value}}
                define L: { X }

                {{definitions}}
                """);

            CreateElmToolkit().UseLibrarySetInvoker(library, invoker =>
            {
                var context = FhirCqlContext.ForBundle();
                cases.Select((c, i) => $"{c.Expression}: {invoker.InvokeLibraryDefinition(context, library.VersionedLibraryIdentifier!, $"Case {i}") ?? "null"}")
                    .Should().Equal(cases.Select(c => $"{c.Expression}: {c.Expected}"));
            });
        }
    }
}
