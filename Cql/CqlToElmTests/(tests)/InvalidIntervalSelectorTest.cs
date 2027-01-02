/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Xml.Linq;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// "Note that the ending boundary must be greater than or equal to the starting boundary to construct a valid
    /// interval. Attempting to specify an invalid Interval will result in a run-time error." (CQL 1.5.3 Errata 2,
    /// Author's Guide, Interval Values)
    /// </summary>
    [TestClass]
    public class InvalidIntervalSelectorTest : Base
    {
        private static object? Evaluate(string cql) =>
            Run(CreateCqlToolkit().Expression(cql), CreateTempLibrary());

        [TestMethod]
        // The specification's own examples.
        [DataRow("Interval[1, -1]")]
        [DataRow("Interval[1, 1)")]
        // Low beyond high, for every point type.
        [DataRow("Interval[5, 3]")]
        [DataRow("Interval(5, 3)")]
        [DataRow("Interval[5L, 3L]")]
        [DataRow("Interval[5.0, 3.0]")]
        [DataRow("Interval[5 'mg', 3 'mg']")]
        [DataRow("Interval[@2024-03-01, @2024-02-01]")]
        [DataRow("Interval[@2024-03-01T10:00:00.0Z, @2024-03-01T09:00:00.0Z]")]
        [DataRow("Interval[@T10:00, @T09:00]")]
        // Equal boundaries of which one is open.
        [DataRow("Interval[5, 5)")]
        [DataRow("Interval(5, 5]")]
        [DataRow("Interval(5, 5)")]
        [DataRow("Interval(5L, 5L]")]
        [DataRow("Interval[5.0, 5.0)")]
        [DataRow("Interval[5 'mg', 5 'mg')")]
        [DataRow("Interval[@2024-03-01, @2024-03-01)")]
        [DataRow("Interval(@2024-03-01T10:00:00.0Z, @2024-03-01T10:00:00.0Z]")]
        [DataRow("Interval(@T10:00, @T10:00)")]
        // No point between the open boundaries of a numeric interval: its closed form starts beyond its end.
        [DataRow("Interval(5, 6)")]
        [DataRow("Interval(5L, 6L)")]
        [DataRow("Interval(5.0, 5.00000001)")]
        // An open boundary at the limit of the point type: no point lies beyond it, whatever the other boundary is.
        [DataRow("Interval(2147483647, null]")]
        [DataRow("Interval(2147483647, null)")]
        [DataRow("Interval[null, -2147483648)")]
        [DataRow("Interval(null, -2147483648)")]
        [DataRow("Interval(9223372036854775807L, null]")]
        [DataRow("Interval[null, -9223372036854775808L)")]
        [DataRow("Interval(99999999999999999999.99999999, null]")]
        [DataRow("Interval[null, -99999999999999999999.99999999)")]
        [DataRow("Interval(99999999999999999999.99999999 'mg', null]")]
        [DataRow("Interval[null, -99999999999999999999.99999999 'mg')")]
        [DataRow("Interval(@9999-12-31, null]")]
        [DataRow("Interval[null, @0001-01-01)")]
        [DataRow("Interval(@9999-12-31T23:59:59.999, null]")]
        [DataRow("Interval[null, @0001-01-01T00:00:00.000)")]
        [DataRow("Interval(@T23:59:59.999, null]")]
        [DataRow("Interval[null, @T00:00:00.000)")]
        [DataRow("start of Interval(2147483647, null]")]
        [DataRow("2147483647 in Interval(2147483647, null]")]
        // Boundaries computed at run time.
        [DataRow("Interval(maximum Integer, null]")]
        [DataRow("Interval[Max({ 5, 4 }), Min({ 3, 4 })]")]
        [DataRow("Interval[@2024-03-01, @2024-03-01 - 1 day]")]
        public void InvalidSelector_SignalsAnError(string cql)
        {
            var thrown = Assert.ThrowsException<CqlException<CqlInvalidIntervalError>>(() => Evaluate(cql));

            thrown.Error.Should().BeAssignableTo<ICqlEvaluationError>();
        }

        [TestMethod]
        [DataRow("Interval[3, 5]")]
        [DataRow("Interval[5, 5]")]
        [DataRow("Interval(5, 7)")]
        [DataRow("Interval[5, 6)")]
        [DataRow("Interval[5L, 5L]")]
        [DataRow("Interval(5.0, 5.00000002)")]
        [DataRow("Interval[@2024-03-01, @2024-03-01]")]
        [DataRow("Interval[@2024-03-01, @2024-03-02)")]
        [DataRow("Interval(@2024-03-01, @2024-03-02)")]
        [DataRow("Interval[@T09:00, @T09:00]")]
        // A null boundary is the minimum or maximum of the point type, or unknown.
        [DataRow("Interval[5, null]")]
        [DataRow("Interval[null, 3]")]
        [DataRow("Interval(5, null)")]
        [DataRow("Interval[null as Integer, null as Integer]")]
        [DataRow("Interval[@2024-03-01, null)")]
        // A closed boundary at the limit of the point type, or an open one just inside it.
        [DataRow("Interval[2147483647, null]")]
        [DataRow("Interval[2147483647, null)")]
        [DataRow("Interval(2147483646, null]")]
        [DataRow("Interval[null, -2147483648]")]
        [DataRow("Interval[null, -2147483647)")]
        [DataRow("Interval(99999999999999999999.99999998, null]")]
        [DataRow("Interval(99999999999999999999.99999998 'mg', null]")]
        [DataRow("Interval[@9999-12-31, null]")]
        [DataRow("Interval(@9999-12-30, null]")]
        [DataRow("Interval[null, @0001-01-02)")]
        [DataRow("Interval(@T23:59:59.998, null]")]
        // A date or time of a coarser precision is not known to be the limit.
        [DataRow("Interval(@9999, null]")]
        [DataRow("Interval[null, @T00:00)")]
        // The order of the boundaries is unknown, so the selector is not known to be invalid.
        [DataRow("Interval[@2024, @2024-03]")]
        [DataRow("Interval[@2024-03, @2024]")]
        [DataRow("Interval[@2024-03-01T10, @2024-03-01T10:30:00.0)")]
        public void ValidSelector_GivesAnInterval(string cql) =>
            Evaluate(cql).Should().NotBeNull();

        [TestMethod]
        public void InvalidSelector_NamesTheIntervalAsWritten()
        {
            var thrown = Assert.ThrowsException<CqlException<CqlInvalidIntervalError>>(() => Evaluate("Interval(5, 6)"));

            thrown.Error.Low.Should().Be(5);
            thrown.Error.High.Should().Be(6);
            thrown.Error.LowClosed.Should().BeFalse();
            thrown.Error.HighClosed.Should().BeFalse();
            thrown.Error.GetMessage().Should().Be(
                "The interval (5, 6) is not valid: the low boundary must be less than the high boundary, "
                + "or equal to it when both boundaries are closed, and the interval must contain at least one point.");
        }

        [TestMethod]
        public void InvalidSelector_NamesANullBoundary()
        {
            var thrown = Assert.ThrowsException<CqlException<CqlInvalidIntervalError>>(
                () => Evaluate("Interval(2147483647, null]"));

            thrown.Error.Low.Should().Be(int.MaxValue);
            thrown.Error.High.Should().BeNull();
            thrown.Error.GetMessage().Should().StartWith("The interval (2147483647, null] is not valid: ");
        }

        [TestMethod]
        public void InvalidSelector_IsNotEvaluatedWhereItsBranchIsNotTaken() =>
            Evaluate("if 3 < 5 then Interval[3, 5] else Interval[5, 3]").Should().BeOfType<CqlInterval<int?>>();

        /// <summary>
        /// The conformance suite marks these cases <c>invalid="true"</c>: evaluating them must signal an error.
        /// </summary>
        [TestMethod]
        [DataRow("InvalidIntegerInterval")]
        [DataRow("InvalidIntegerIntervalA")]
        public void ConformanceCase_SignalsAnError(string testName)
        {
            var file = XDocument.Load(Path.Combine("Input", "DQIC", "CqlIntervalOperatorsTest.xml"));
            var expression = file.Descendants()
                .Single(e => e.Name.LocalName == "test" && (string?)e.Attribute("name") == testName)
                .Elements()
                .Single(e => e.Name.LocalName == "expression");

            ((string?)expression.Attribute("invalid")).Should().Be("true");
            Assert.ThrowsException<CqlException<CqlInvalidIntervalError>>(() => Evaluate(expression.Value));
        }
    }
}
