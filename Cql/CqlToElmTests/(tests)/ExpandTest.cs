/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.CqlToElm.Test
{
    [TestClass]
    public class ExpandCollapseTest : Base
    {
        [TestMethod]
        public void ExpandUnitUnspecified()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1, 4], Interval[4, 8], Interval[7, 9] }");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
        }

        [TestMethod]
        public void ExpandPerDay()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[@2018-01-01, @2018-01-04] } per day");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
        }

        [TestMethod]
        public void ExpandPer2Days()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[@2018-01-01, @2018-01-04] } per 2 days");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
        }

        [TestMethod]
        public void ExpandIntervalPer2()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval [1, 10] } per 2");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
        }


        [TestMethod]
        public void Expand_List_Interval()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[10.0, 10.0] } per 0.1");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            expand.operand.Length.Should().Be(2);
            expand.operand[0].Should().HaveType(SystemTypes.DecimalType.ToIntervalType().ToListType());
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            result!.Select(i => (i!.low, i.high)).Should().Equal((10.0m, 10.0m));
        }

        [TestMethod]
        public void ExpandIntegerIntervalPerFractional()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[10, 10] } per 0.1");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            // CQL 1.5.3, Appendix B, Expand: "For numeric intervals, adding the per to the lower boundary produces a more
            // precise value for the output intervals." An interval of Integer cannot hold such a value, so a per with a
            // fractional component signals an error. The invoker does not wrap exceptions, so the run-time error
            // surfaces directly.
            Assert.ThrowsException<CqlException<CqlExpandFractionalPerError>>(() => Run(expand, lib));
        }

        [TestMethod]
        public void ExpandSingleIntegerIntervalPerFractional()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[10, 10] per 0.1");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Assert.ThrowsException<CqlException<CqlExpandFractionalPerError>>(() => Run(expand, lib));
        }

        [TestMethod]
        public void ExpandIntegerIntervalPer1D0()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1, 3] } per 1.0");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<int?>>>(expand, lib);
            result.Should().NotBeNull();
            // A per of 1.0 has no fractional component, so it is compatible with an Integer interval.
            result!.Select(i => (i!.low, i.high)).Should().Equal((1, 1), (2, 2), (3, 3));
        }

        [TestMethod]
        public void ExpandDecimalIntervalPer0D1()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[10.0, 10.3] } per 0.1");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            // The boundaries of the resulting intervals have the precision of the per.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (10.0m, 10.0m),
                (10.1m, 10.1m),
                (10.2m, 10.2m),
                (10.3m, 10.3m));
        }

        [TestMethod]
        public void ExpandSingleDecimalIntervalPer0D1()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[10.0, 10.3] per 0.1");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<decimal?>>(expand, lib);
            result.Should().NotBeNull();
            result!.Should().Equal(10.0m, 10.1m, 10.2m, 10.3m);
        }

        [TestMethod]
        public void ExpandDecimalIntervalPer0D5EndsBeforeUpperBoundary()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[10.0, 12.5] } per 0.5");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            // The candidate starting at 12.5 would end at 12.9, past the upper boundary.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (10.0m, 10.4m),
                (10.5m, 10.9m),
                (11.0m, 11.4m),
                (11.5m, 11.9m),
                (12.0m, 12.4m));
        }

        [TestMethod]
        public void ExpandDecimalIntervalPer1D0()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[10.0, 12.5] } per 1.0");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            // A per of 1.0 has one decimal, unlike a per of 1, so the intervals end at one decimal. The candidate
            // starting at 12.0 would end at 12.9, past the upper boundary.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (10.0m, 10.9m),
                (11.0m, 11.9m));
        }

        [TestMethod]
        public void ExpandSingleDecimalIntervalPer1D0()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[10.0, 12.5] per 1.0");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<decimal?>>(expand, lib);
            result.Should().NotBeNull();
            result!.Should().Equal(10.0m, 11.0m);
        }

        [TestMethod]
        public void ExpandDecimalIntervalPer1D00()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[10.0, 12.5] } per 1.00");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            // The per has two decimals, so the intervals end at two decimals.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (10.0m, 10.99m),
                (11.0m, 11.99m));
        }

        [TestMethod]
        public void ExpandDecimalIntervalOpenUpperBoundaryPer0D5()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1.0, 2.0) } per 0.5");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (1.0m, 1.4m),
                (1.5m, 1.9m));
        }

        [TestMethod]
        public void ExpandSingleDecimalIntervalPer0D5()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[10.0, 12.5] per 0.5");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<decimal?>>(expand, lib);
            result.Should().NotBeNull();
            // The point form returns the starting point of each interval the list form would contribute.
            result!.Should().Equal(10.0m, 10.5m, 11.0m, 11.5m, 12.0m);
        }

        [TestMethod]
        public void ExpandDecimalIntervalPerFinerThanBoundaries()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1.0, 1.5] } per 0.25");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            // CQL 1.5.3, Appendix B, Expand: "For numeric intervals, adding the per to the lower boundary produces a
            // more precise value for the output intervals." The candidate starting at 1.50 would end at 1.74.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (1.0m, 1.24m),
                (1.25m, 1.49m));
        }

        [TestMethod]
        public void ExpandIntegerIntervalPer0()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1, 10] } per 0");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandDecimalIntervalPerNegative()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1.0, 2.0] } per -1");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandLongIntervalPer0()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1L, 10L] } per 0");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandDateTimeIntervalPer0Milliseconds()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[@2023-01-01T00:00:00.000Z, @2023-01-01T00:00:00.001Z] } per 0 milliseconds");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandTimeIntervalPer0Milliseconds()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[@T00:00:00.000, @T00:00:00.001] } per 0 milliseconds");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandDecimalIntervalPer0D5()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1.0, 2.0] } per 0.5");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            // Each interval ends one unit of per's scale below the next start; only those ending on or before 2.0 are contributed.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (1.0m, 1.4m),
                (1.5m, 1.9m));
        }

        [TestMethod]
        public void ExpandIntegerIntervalPer3()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1, 10] } per 3 '1'");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<int?>>>(expand, lib);
            result.Should().NotBeNull();
            // The candidate starting at 10 would end at 12, past the upper boundary.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (1, 3),
                (4, 6),
                (7, 9));
        }

        [TestMethod]
        public void ExpandSingleIntegerIntervalPer3()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[1, 10] per 3 '1'");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<int?>>(expand, lib);
            result.Should().NotBeNull();
            // The point form returns the starting point of each interval the list form would contribute.
            result!.Should().Equal(1, 4, 7);
        }

        [TestMethod]
        public void ExpandDecimalIntervalNarrowerThanPer()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1.0, 1.2] } per 0.5");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            // The only candidate, [1.0, 1.4], ends past the upper boundary.
            result.Should().NotBeNull().And.BeEmpty();
        }

        [TestMethod]
        public void ExpandIntegerIntervalNarrowerThanPer()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1, 10] } per 20 '1'");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<int?>>>(expand, lib);
            // The only candidate, [1, 20], ends past the upper boundary.
            result.Should().NotBeNull().And.BeEmpty();
        }

        [TestMethod]
        public void ExpandLongIntervalPer3()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1L, 10L] } per 3 '1'");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<long?>>>(expand, lib);
            result.Should().NotBeNull();
            // The candidate starting at 10 would end at 12, past the upper boundary.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (1L, 3L),
                (4L, 6L),
                (7L, 9L));
        }

        [TestMethod]
        public void ExpandSingleLongIntervalPer3()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[1L, 10L] per 3 '1'");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<long?>>(expand, lib);
            result.Should().NotBeNull();
            // The point form returns the starting point of each interval the list form would contribute.
            result!.Should().Equal(1L, 4L, 7L);
        }

        [TestMethod]
        public void ExpandLongIntervalNarrowerThanPer()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1L, 10L] } per 20 '1'");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<long?>>>(expand, lib);
            // The only candidate, [1, 20], ends past the upper boundary.
            result.Should().NotBeNull().And.BeEmpty();
        }

        [TestMethod]
        public void ExpandDateIntervalPer3DaysDoesNotDivide()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[@2018-01-01, @2018-01-04] } per 3 days");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<CqlDate?>>>(expand, lib);
            result.Should().NotBeNull();
            // The candidate starting at @2018-01-04 would end at @2018-01-06, past the upper boundary.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (new CqlDate(2018, 1, 1), new CqlDate(2018, 1, 3)));
        }

        [TestMethod]
        public void ExpandDecimalIntervalPer0D5FinerBoundaries()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[1.00, 2.50] } per 0.5");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<decimal?>>>(expand, lib);
            result.Should().NotBeNull();
            // Boundaries finer than per's scale are truncated to it and the intervals are emitted at that scale, so
            // three intervals fit where the same range at per's own scale ([1.0, 2.0]) admits only two.
            result!.Select(i => (i!.low, i.high)).Should().Equal(
                (1.0m, 1.4m),
                (1.5m, 1.9m),
                (2.0m, 2.4m));
        }

        [TestMethod]
        public void ExpandSingleDecimalIntervalPer1()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[1.0, 10.0] per 1 '1'");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<decimal?>>(expand, lib);
            result.Should().NotBeNull();
            // The boundaries are truncated to per's scale, so the point at the upper boundary still fits.
            result!.Should().Equal(1.0m, 2.0m, 3.0m, 4.0m, 5.0m, 6.0m, 7.0m, 8.0m, 9.0m, 10.0m);
        }

        [TestMethod]
        public void ExpandTimeIntervalPerHourWithMillisecondBoundaries()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[@T10:00:00.000, @T12:00:00.000] } per hour");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<CqlTime?>>>(expand, lib);
            result.Should().NotBeNull();
            // Truncation to per precision does not depend on the boundaries having a remainder below the per unit,
            // so the truncated upper boundary @T12 admits the interval starting at @T12.
            result!.Select(i => (i!.low!.Value.ToString(), i.high!.Value.ToString())).Should().Equal(
                ("10", "10"),
                ("11", "11"),
                ("12", "12"));
        }

        [TestMethod]
        public void ExpandTimeIntervalPerHourTruncatesBoundaries()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[@T10:00, @T12:30] } per hour");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            var result = Run<IEnumerable<CqlInterval<CqlTime?>>>(expand, lib);
            result.Should().NotBeNull();
            // Boundaries more precise than per are truncated to per precision before the end check, so the
            // truncated upper boundary @T12 still admits the interval starting at @T12 (§9.B, expand).
            result!.Select(i => (i!.low!.Value.ToString(), i.high!.Value.ToString())).Should().Equal(
                ("10", "10"),
                ("11", "11"),
                ("12", "12"));
        }

        [TestMethod]
        public void ExpandDateIntervalPer0Days()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand { Interval[@2018-01-01, @2018-01-04] } per 0 days");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandSingleIntegerIntervalPer0()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[1, 10] per 0");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandSingleDecimalIntervalPerNegative()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[1.0, 2.0] per -1");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandSingleLongIntervalPer0()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[1L, 10L] per 0");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandSingleDateIntervalPer0Days()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[@2018-01-01, @2018-01-04] per 0 days");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandSingleDateTimeIntervalPer0Milliseconds()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[@2023-01-01T00:00:00.000Z, @2023-01-01T00:00:00.001Z] per 0 milliseconds");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void ExpandSingleTimeIntervalPer0Milliseconds()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("expand Interval[@T00:00:00.000, @T00:00:00.001] per 0 milliseconds");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Expand>();
            Run(expand, lib).Should().BeNull();
        }

        [TestMethod]
        public void CollapseUnitUnspecified()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("collapse { Interval[1, 4], Interval[4, 8], Interval[7, 9] }");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Collapse>();
        }


        [TestMethod]
        public void CollapseIntervalPerDay()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("collapse { Interval [1, 10] } per day");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Collapse>();
        }


        [TestMethod]
        public void CollapseIntervalPer2Day()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("collapse { Interval [1, 10] } per 2 day");
            var expand = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Collapse>();
        }

        [TestMethod]
        public void DateTimeCollapse()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("collapse { Interval[DateTime(2012, 1, 1), DateTime(2012, 1, 15)], Interval[DateTime(2012, 1, 10), DateTime(2012, 1, 25)], Interval[DateTime(2012, 5, 10), DateTime(2012, 5, 25)], Interval[DateTime(2012, 5, 20), DateTime(2012, 5, 30)] }");
            var collapse = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Collapse>();
            // expected {Interval [ @2012-01-01T, @2012-01-25T ], Interval [ @2012-05-10T, @2012-05-30T ]}
            var result = Run(collapse, lib);
        }

        // Appendix B, Interval Operators, Collapse: "If the source argument is null, the result is null."
        [DataTestMethod]
        [DataRow("collapse null")]
        [DataRow("collapse null per day")]
        [DataRow("collapse null per 2 days")]
        [DataRow("collapse null per null")]
        public void CollapseOfTheNullLiteral_IsNull(string cql)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(cql);
            var collapse = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Collapse>();
            var intervalsOfAny = SystemTypes.AnyType.ToIntervalType().ToListType();
            collapse.Should().HaveType(intervalsOfAny);
            collapse.operand.Length.Should().Be(2);
            collapse.operand[0].Should().BeOfType<As>().Which.operand.Should().BeOfType<Null>();
            collapse.operand[0].Should().HaveType(intervalsOfAny);
            collapse.operand[1].Should().HaveType(SystemTypes.QuantityType);
            Run(collapse, lib).Should().BeNull();
        }

        [TestMethod]
        public void CollapseOfTheNullLiteral_IsNullWhereItIsAnOperand()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("(collapse null) is null");
            var isNull = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<IsNull>();
            Run(isNull, lib).Should().Be(true);
        }

        [TestMethod]
        public void CollapseOfATypedNull_KeepsItsPointType()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("collapse (null as List<Interval<Integer>>)");
            var collapse = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Collapse>();
            collapse.Should().HaveType(SystemTypes.IntegerType.ToIntervalType().ToListType());
            Run(collapse, lib).Should().BeNull();
        }

        // Appendix B, Interval Operators, Collapse: "If the list of intervals contains a single interval, the
        // result is a list with that interval. If the list of intervals contains nulls, they will be excluded
        // from the resulting list." An interval of Any has no point type: a closed null boundary is the start or
        // the end of the whole domain, an open one is unknown, and only intervals known to overlap are merged.
        [DataTestMethod]
        [DataRow("collapse { Interval(null, null) }", "()")]
        [DataRow("collapse { Interval(null, null) } per day", "()")]
        [DataRow("collapse { Interval[null, null] }", "[]")]
        [DataRow("collapse { Interval(null, null), Interval(null, null) }", "() ()")]
        [DataRow("collapse { Interval[null, null], Interval[null, null] }", "[]")]
        [DataRow("collapse { Interval(null, null), Interval[null, null] }", "[]")]
        [DataRow("collapse { Interval[null, null], Interval(null, null) }", "[]")]
        [DataRow("collapse { Interval[null, null), Interval(null, null), Interval[null, null) }", "[) ()")]
        [DataRow("collapse { Interval(null, null], Interval[null, null), Interval(null, null] }", "(] [)")]
        public void CollapseOfIntervalsOfAny_MergesOnlyWhatIsKnownToOverlap(string cql, string expected)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(cql);
            var collapse = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Collapse>();
            var intervalsOfAny = SystemTypes.AnyType.ToIntervalType().ToListType();
            collapse.Should().HaveType(intervalsOfAny);
            collapse.operand[0].Should().HaveType(intervalsOfAny);
            var result = ((IEnumerable<CqlInterval<object>?>)Run(collapse, lib)!).ToList();
            result.Should().OnlyContain(interval => interval != null && interval.low == null && interval.high == null);
            string.Join(" ", result.Select(interval => (interval!.lowClosed == true ? "[" : "(") + (interval.highClosed == true ? "]" : ")")))
                  .Should().Be(expected);
        }

        [TestMethod]
        public void CollapseOfATypedNullListOfIntervalsOfAny_IsNull()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("collapse (null as List<Interval<Any>>)");
            var collapse = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Collapse>();
            Run(collapse, lib).Should().BeNull();
        }

        [TestMethod]
        public void CollapseOfIntervalsOfAny_IsAListThatExists()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("exists (collapse { Interval(null, null) })");
            var exists = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Exists>();
            Run(exists, lib).Should().Be(true);
        }
    }
}
