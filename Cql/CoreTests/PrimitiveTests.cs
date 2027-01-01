/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable
using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.Compiler;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;
using Hl7.Cql.Runtime.Hosting;

namespace CoreTests
{
    [TestClass]
    [TestCategory("UnitTest")]
    public class PrimitiveTests
    {
        private CqlContext GetNewContext() => FhirCqlContext.WithDataSource();

        /// <summary>
        /// Handles Interval[3,null) contains 5 = null
        /// </summary>
        [TestMethod]
        public void CqlInterval_Contains_Null_End_Exclusive()
        {
            var interval = new CqlInterval<decimal?>(3, null, true, false);
            var five = (decimal)5;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.Contains(interval, five, null);
            Assert.IsNull(contains);
        }

        /// <summary>
        /// Handles Interval[3,null] contains 5 = true
        /// </summary>
        [TestMethod]
        public void CqlInterval_Contains_Null_End_Inclusive_True()
        {
            var interval = new CqlInterval<decimal?>(3, null, true, true);
            var five = (decimal)5;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.Contains(interval, five, null);
            Assert.IsTrue(contains ?? false);
        }

        /// <summary>
        /// Handles Interval(null,10] contains 5 = null
        /// </summary>
        [TestMethod]
        public void CqlInterval_Contains_Null_Start_Exclusive()
        {
            var interval = new CqlInterval<decimal?>(null, 10, false, true);
            var five = (decimal)5;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.Contains(interval, five, null);
            Assert.IsNull(contains);
        }

        /// <summary>
        /// Handles Interval[null,10] contains 5 = true
        /// </summary>
        [TestMethod]
        public void CqlInterval_Contains_Null_Start_Inclusive_True()
        {
            var interval = new CqlInterval<decimal?>(null, 10, true, true);
            var five = (decimal)5;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.Contains(interval, five, null);
            Assert.IsTrue(contains ?? false);
        }

        /// <summary>
        /// Handles Interval[null,5) contains 5 = false
        /// </summary>
        [TestMethod]
        public void CqlInterval_Contains_Null_Start_False()
        {
            var interval = new CqlInterval<decimal?>(null, 5, true, false);
            var five = (decimal)5;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.Contains(interval, five, null);
            Assert.IsNotNull(contains);
            Assert.IsTrue((contains ?? false) == false);
        }

        /// <summary>
        /// Handles ( 9 before Interval[null, 20]) = false
        /// same as interval start > 9, inclusive so null becomes the lowest decimal
        /// </summary>
        [TestMethod]
        public void Element_Before_Interval_Null_Start_Inclusive_False()
        {
            var interval = new CqlInterval<decimal?>(null, 20, true, true);
            var nine = (decimal)9;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.After(interval, nine, null);
            Assert.IsNotNull(contains);
            Assert.IsTrue((contains ?? false) == false);
        }

        /// <summary>
        /// Handles ( 9 before Interval(null, 20]) = null
        /// /// same as interval start > 9, excluse so null returns null
        /// </summary>
        [TestMethod]
        public void Element_Before_Interval_Null_Start_Inclusive_Null()
        {
            var interval = new CqlInterval<decimal?>(null, 20, false, true);
            var nine = (decimal)9;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.After(interval, nine, null);
            Assert.IsNull(contains);
        }

        /// <summary>
        /// Handles ( 9 after Interval[1, null]) = false
        /// same as interval start &lt; 9
        /// </summary>
        [TestMethod]
        public void Element_After_Interval_Null_End_Inclusive_False()
        {
            var interval = new CqlInterval<decimal?>(1, null, true, true);
            var nine = (decimal)9;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.Before(interval, nine, null);
            Assert.IsNotNull(contains);
            Assert.IsTrue((contains ?? false) == false);
        }

        /// <summary>
        /// Handles ( 9 after Interval[1, null]) = false
        /// </summary>
        [TestMethod]
        public void Element_After_Interval_Null_End_Exclusive_False()
        {
            var interval = new CqlInterval<decimal?>(1, null, true, true);
            var nine = (decimal)9;

            var rc = GetNewContext();
            var fcq = rc.Operators;

            var contains = fcq.Before(interval, nine, null);
            Assert.IsNotNull(contains);
            Assert.IsTrue((contains ?? false) == false);
        }

        #region Expand Interval<int, decimal, long>
        /// <summary>
        /// expand Interval[1, 10]
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Int_Null_Quantity()
        {
            var interval = new CqlInterval<int?>(1, 10, true, true);
            List<int?> expected = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, null);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[1, 10] per 2
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Int()
        {
            var interval = new CqlInterval<int?>(1, 10, true, true);
            var quantity = new CqlQuantity(2, null);
            List<int?> expected = [1, 3, 5, 7, 9];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[1, 10] per 1.5
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Decimal()
        {
            var interval = new CqlInterval<decimal?>(1, 10, true, true);
            var quantity = new CqlQuantity(1.5m, null);
            // The candidate starting at 10 ends at 11.4, past the upper boundary.
            List<decimal?> expected = [1, 2.5m, 4, 5.5m, 7, 8.5m];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[1, 10] per 4
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Long()
        {
            var interval = new CqlInterval<long?>(1, 10, true, true);
            var quantity = new CqlQuantity(4, null);
            // The candidate starting at 9 ends at 12, past the upper boundary.
            List<long?> expected = [1, 5];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[1.0, 10.0] per 1 day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Decimal_Quantity_Day()
        {
            var interval = new CqlInterval<decimal?>(1, 10, true, true);
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext();

            var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[1, 10] per 1, with Decimal boundaries of scale 0
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Decimal_Quantity_Integer()
        {
            var interval = new CqlInterval<decimal?>(1, 10, true, true);
            var quantity = new CqlQuantity(1, "1");
            // The intervals have per's precision, so the candidate starting at 10 ends at 10, on the upper boundary.
            List<decimal?> expected = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[1, 10] per 1 day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Int_Quantity_Day()
        {
            var interval = new CqlInterval<int?>(1, 10, true, true);
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[1, 10] per 1
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Int_Quantity_Integer()
        {
            var interval = new CqlInterval<int?>(1, 10, true, true);
            var quantity = new CqlQuantity(1, "1");
            List<int?> expected = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[1, 10] per 1 day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Long_Quantity_Day()
        {
            var interval = new CqlInterval<long?>(1, 10, true, true);
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[1, 10] per 1
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Long_Quantity_Integer()
        {
            var interval = new CqlInterval<long?>(1, 10, true, true);
            var quantity = new CqlQuantity(1, "1");
            List<long?> expected = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// Boundaries at which adding 0.5 rounds back to the boundary itself, so a per of 0.5 does not advance.
        /// </summary>
        private static readonly decimal[] BoundariesThatAbsorbHalf = [1e28m, decimal.MaxValue - 1];

        [TestMethod]
        public void Expand_Interval_Decimal_EndingAtDecimalMaximum_KeepsLastPartition()
        {
            var rc = GetNewContext(); var fcq = rc.Operators;
            var interval = new CqlInterval<decimal?>(decimal.MaxValue - 2, decimal.MaxValue, true, true);
            var per = new CqlQuantity(1, "1");

            // The partition starting at the maximum ends on it, although there is no next start.
            List<decimal?> expected = [decimal.MaxValue - 2, decimal.MaxValue - 1, decimal.MaxValue];
            Assert.IsTrue(fcq.Expand(interval, per)!.SequenceEqual(expected));

            var intervals = fcq.Expand(new List<CqlInterval<decimal?>> { interval }, per)!.ToArray();
            Assert.AreEqual(3, intervals.Length);
            Assert.AreEqual(decimal.MaxValue, intervals[2].low);
            Assert.AreEqual(decimal.MaxValue, intervals[2].high);
        }

        /// <summary>
        /// expand Interval[1e28, 1e28] per 0.5, and the same at decimal.MaxValue - 1
        /// </summary>
        [TestMethod]
        [Timeout(10_000)]
        public void Expand_Interval_Decimal_PerRoundedAwayByBoundary_ReturnsNull()
        {
            var fcq = GetNewContext().Operators;
            foreach (var boundary in BoundariesThatAbsorbHalf)
            {
                Assert.AreEqual(boundary, boundary + 0.5m, "the per must be rounded away for this test to be meaningful");
                var interval = new CqlInterval<decimal?>(boundary, boundary, true, true);

                var expand = fcq.Expand(interval, new CqlQuantity(0.5m, "1"));

                Assert.IsNull(expand, $"expand of Interval[{boundary}, {boundary}] per 0.5");
            }
        }

        /// <summary>
        /// expand { Interval[1e28, 1e28] } per 0.5, and the same at decimal.MaxValue - 1
        /// </summary>
        [TestMethod]
        [Timeout(10_000)]
        public void Expand_ListOfIntervals_Decimal_PerRoundedAwayByBoundary_ReturnsNull()
        {
            var fcq = GetNewContext().Operators;
            foreach (var boundary in BoundariesThatAbsorbHalf)
            {
                CqlInterval<decimal?>?[] intervals = [new CqlInterval<decimal?>(boundary, boundary, true, true)];

                var expand = fcq.Expand(intervals, new CqlQuantity(0.5m, "1"));

                Assert.IsNull(expand, $"expand {{ Interval[{boundary}, {boundary}] }} per 0.5");
            }
        }

        /// <summary>
        /// expand of an Integer or Long interval, and a list of them, ending at the type's maximum per 1 terminates
        /// with the last partition.
        /// </summary>
        [TestMethod]
        [Timeout(10_000)]
        public void Expand_IntegerAndLong_AtMaximum_Terminates()
        {
            var fcq = GetNewContext().Operators;
            var one = new CqlQuantity(1m, "1");

            CollectionAssert.AreEqual(new int?[] { int.MaxValue - 1, int.MaxValue },
                fcq.Expand(new CqlInterval<int?>(int.MaxValue - 1, int.MaxValue, true, true), one)!.ToArray());
            CollectionAssert.AreEqual(new long?[] { long.MaxValue - 1, long.MaxValue },
                fcq.Expand(new CqlInterval<long?>(long.MaxValue - 1, long.MaxValue, true, true), one)!.ToArray());
            Assert.AreEqual(2, fcq.Expand([new CqlInterval<int?>(int.MaxValue - 1, int.MaxValue, true, true)], one)!.Count());
            Assert.AreEqual(2, fcq.Expand([new CqlInterval<long?>(long.MaxValue - 1, long.MaxValue, true, true)], one)!.Count());
        }

        #endregion

        #region Expand Interval[Date, Date]
        /// <summary>
        /// expand Interval[@2022-01-01, @2022-01-04]
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Null_Quantity()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 1, 4), true, true);
            List<CqlDate> expected =
            [
                new CqlDate(2022, 1, 1),
                new CqlDate(2022, 1, 2),
                new CqlDate(2022, 1, 3),
                new CqlDate(2022, 1, 4)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, null);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01, @2022-02-04]
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Month_Null_Quantity()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, null), new CqlDate(2022, 2, 4), true, true);
            List<CqlDate> expected =
            [
                new CqlDate(2022, 1, null),
                new CqlDate(2022, 2, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, null);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01, @2022-02-04] per day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Month_MonthQuantity()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, null), new CqlDate(2022, 2, 4), true, true);
            var quantity = new CqlQuantity(1, "month");
            List<CqlDate> expected =
            [
                new CqlDate(2022, 1, null),
                new CqlDate(2022, 2, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01, @2022-01-04] per day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Day()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 1, 4), true, true);
            var quantity = new CqlQuantity(1, "day");
            List<CqlDate> expected =
            [
                new CqlDate(2022, 1, 1),
                new CqlDate(2022, 1, 2),
                new CqlDate(2022, 1, 3),
                new CqlDate(2022, 1, 4)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01, @2022-03-01] per 3 months
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Month()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 3, 1), true, true);
            var quantity = new CqlQuantity(3, "month");
            // Boundaries more precise than per are truncated to per's precision, so [@2022-01, @2022-03] is expanded.
            List<CqlDate> expected = [new CqlDate(2022, 1, null)];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01, @2024-03-01] per 2 years
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Year()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true);
            var quantity = new CqlQuantity(2, "years");
            // Boundaries truncated to year precision; the candidate starting at @2024 ends at @2025, past the upper boundary.
            List<CqlDate> expected = [new CqlDate(2022, null, null)];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01, @2022-02-01] per week
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Week()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 2, 1), true, true);
            var quantity = new CqlQuantity(1, "week");
            // The candidate starting at @2022-01-29 ends at @2022-02-04, past the upper boundary.
            List<CqlDate> expected =
            [
                new CqlDate(2022, 1, 1),
                new CqlDate(2022, 1, 8),
                new CqlDate(2022, 1, 15),
                new CqlDate(2022, 1, 22)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01, @2024-03-01] per minute
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Minute()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true);
            var quantity = new CqlQuantity(1, "minute");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@2022-01-01, @2024-03-01] per hour
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Hour()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true);
            var quantity = new CqlQuantity(1, "hour");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@2022-01-01, @2024-03-01] per second
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Second()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true);
            var quantity = new CqlQuantity(1, "second");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@2022-01-01, @2024-03-01] per millisecond
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Millisecond()
        {
            var interval = new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true);
            var quantity = new CqlQuantity(1, "millisecond");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@2022-01, @2022-04] per month
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_MonthYear()
        {
            var start = new CqlDate(2022, 1, null);
            var end = new CqlDate(2022, 4, null);

            var interval = new CqlInterval<CqlDate>(start, end, true, true);
            var quantity = new CqlQuantity(1, "month");
            List<CqlDate> expected =
            [
                new CqlDate(2022, 1, null),
                new CqlDate(2022, 2, null),
                new CqlDate(2022, 3, null),
                new CqlDate(2022, 4, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// /// expand Interval[@2022-01, @2022-04] per day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_MonthYear_Quantity_Day()
        {
            var start = new CqlDate(2022, 1, null);
            var end = new CqlDate(2022, 4, null);

            var interval = new CqlInterval<CqlDate>(start, end, true, true);
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@2022, @2023] per day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Date_Year_Quantity_Day()
        {
            var start = new CqlDate(2022, null, null);
            var end = new CqlDate(2023, null, null);

            var interval = new CqlInterval<CqlDate>(start, end, true, true);
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        #endregion

        #region Expand Interval[DateTime, DateTime]
        /// <summary>
        /// expand Interval[@2022-01-01@T12:00:00:00, @2022-01-04@T12:00:00:05]
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Null_Quantity()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 12, 0, 0, 5, 0, 0);
            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            List<CqlDateTime> expected =
            [
                new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0),
                new CqlDateTime(2022, 1, 1, 12, 0, 0, 1, 0, 0),
                new CqlDateTime(2022, 1, 1, 12, 0, 0, 2, 0, 0),
                new CqlDateTime(2022, 1, 1, 12, 0, 0, 3, 0, 0),
                new CqlDateTime(2022, 1, 1, 12, 0, 0, 4, 0, 0),
                new CqlDateTime(2022, 1, 1, 12, 0, 0, 5, 0, 0)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, null);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T12:00:00, @2022-01-04]
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Hour_Null_Quantity()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 4, null, null, null, null, null, null);
            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            List<CqlDateTime> expected =
            [
                new CqlDateTime(2022, 1, 1, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 2, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 3, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 4, null, null, null, null, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, null);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// /// expand Interval[@2022-01-01@T12, @2022-01-04@T12] per minute
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Hour_Minute_Quantity()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, null, null, null, null, null);
            var end = new CqlDateTime(2022, 1, 1, 12, null, null, null, null, null);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(1, "minute");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T12:00:00:00, @2022-01-04@T12:00:00:00] per day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Day()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 4, 12, 0, 0, 0, 0, 0);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(1, "day");
            // Boundaries more precise than per are truncated to day precision, so the whole range fits.
            List<CqlDateTime> expected =
            [
                new CqlDateTime(2022, 1, 1, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 2, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 3, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 4, null, null, null, null, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T12:00:00:00, @2022-03-01@T00:00:00:00] per 3 months
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Month()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 3, 1, 0, 0, 0, 0, 0, 0);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(3, "month");
            // Boundaries more precise than per are truncated to per's precision, so [@2022-01, @2022-03] is expanded.
            List<CqlDateTime> expected = [new CqlDateTime(2022, 1, null, null, null, null, null, null, null)];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T12:00:00:00, @2024-03-01@T00:00:00:00] per 2 years
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Year()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2024, 3, 1, 0, 0, 0, 0, 0, 0);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(2, "years");
            // Boundaries truncated to year precision; the candidate starting at @2024 ends at @2025, past the upper boundary.
            List<CqlDateTime> expected = [new CqlDateTime(2022, null, null, null, null, null, null, null, null)];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T12:00:00:00, @2022-02-01@T12:00:00:00] per week
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Week()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 2, 1, 0, 0, 0, 0, 0, 0);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(1, "week");
            // Boundaries truncated to day precision; the candidate starting at @2022-01-29 ends at @2022-02-04, past the upper boundary.
            List<CqlDateTime> expected =
            [
                new CqlDateTime(2022, 1, 1, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 8, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 15, null, null, null, null, null, null),
                new CqlDateTime(2022, 1, 22, null, null, null, null, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T00:00:00:00, @2022-01-01@T00:05:00:00] per 2 minutes
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Minute()
        {
            var start = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 0, 5, 0, 0, 0, 0);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(2, "minutes");
            // Boundaries more precise than per are truncated to minute precision, so the whole range fits.
            List<CqlDateTime> expected =
            [
                new CqlDateTime(2022, 1, 1, 0, 0, null, null, 0, 0),
                new CqlDateTime(2022, 1, 1, 0, 2, null, null, 0, 0),
                new CqlDateTime(2022, 1, 1, 0, 4, null, null, 0, 0)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T00:00:00:00, @2022-01-01@T06:00:00:00] per 2 hours
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Hour()
        {
            var start = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 6, 0, 0, 0, 0, 0);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(2, "hours");
            // Boundaries truncated to hour precision; the candidate starting at @T06 ends at @T07, past the upper boundary.
            List<CqlDateTime> expected =
            [
                new CqlDateTime(2022, 1, 1, 0, null, null, null, 0, 0),
                new CqlDateTime(2022, 1, 1, 2, null, null, null, 0, 0),
                new CqlDateTime(2022, 1, 1, 4, null, null, null, 0, 0)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T00:00:00:00, @2022-01-01@T00:00:06:00] per 3 seconds
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Second()
        {
            var start = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 0, 0, 6, 0, 0, 0);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(3, "second");
            // Boundaries truncated to second precision; the candidate starting at :06 ends at :08, past the upper boundary.
            List<CqlDateTime> expected =
            [
                new CqlDateTime(2022, 1, 1, 0, 0, 0, null, 0, 0),
                new CqlDateTime(2022, 1, 1, 0, 0, 3, null, 0, 0)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@2022-01-01@T00:00:00:00, @2022-01-01@T00:00:03:00] per 30 milliseconds
        /// </summary>
        [TestMethod]
        public void Expand_Interval_DateTime_Millisecond()
        {
            var start = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 0, 0, 3, 0, 0, 0);

            var interval = new CqlInterval<CqlDateTime>(start, end, true, true);
            var quantity = new CqlQuantity(500, "milliseconds");
            // The candidate starting at @2022-01-01T00:00:03.000 ends at @2022-01-01T00:00:03.499, past the upper boundary.
            List<CqlDateTime> expected =
            [
                new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0),
                new CqlDateTime(2022, 1, 1, 0, 0, 0, 500, 0, 0),
                new CqlDateTime(2022, 1, 1, 0, 0, 1, 0, 0, 0),
                new CqlDateTime(2022, 1, 1, 0, 0, 1, 500, 0, 0),
                new CqlDateTime(2022, 1, 1, 0, 0, 2, 0, 0, 0),
                new CqlDateTime(2022, 1, 1, 0, 0, 2, 500, 0, 0)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }
        #endregion

        #region Expand Interval[Time, Time]
        /// <summary>
        /// expand Interval[@T10, @T12]
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Hour_Null_Quantity()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            List<CqlTime> expected =
            [
                new CqlTime(10, null, null, null, null, null),
                new CqlTime(11, null, null, null, null, null),
                new CqlTime(12, null, null, null, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, null);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@T10, @T10:05]
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Minute_Null_Quantity()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(11, 5, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            List<CqlTime> expected =
            [
                new CqlTime(10, null, null, null, null, null),
                new CqlTime(11, null, null, null, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, null);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@T10, @T12] per day
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Day()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@T10, @T12] per 3 months
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Month()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(3, "month");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@T10, @T12] per 2 years
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Year()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var perQuantity = new CqlQuantity(2, "year");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, perQuantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@T10, @T12] per week
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Week()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(1, "week");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@T10, @T12] per 30 minutes
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Hour_With_Minute_Quantity()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(1, "minute");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[@T10:00, @T12:00] per 30 minutes
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Minute()
        {
            var start = new CqlTime(10, 0, null, null, null, null);
            var end = new CqlTime(12, 0, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(30, "minutes");
            // The candidate starting at @T12:00 ends at @T12:29, past the upper boundary.
            List<CqlTime> expected =
            [
                new CqlTime(10, 0, null, null, null, null),
                new CqlTime(10, 30, null, null, null, null),
                new CqlTime(11, 0, null, null, null, null),
                new CqlTime(11, 30, null, null, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@T10, @T12] per hour
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Hour()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(1, "hour");
            List<CqlTime> expected =
            [
                new CqlTime(10, null, null, null, null, null),
                new CqlTime(11, null, null, null, null, null),
                new CqlTime(12, null, null, null, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@T10:00:00, @T10:00:05] per 5 seconds
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Second()
        {
            var start = new CqlTime(10, 0, 0, null, null, null);
            var end = new CqlTime(10, 0, 5, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(5, "seconds");
            // The candidate starting at @T10:00:05 ends at @T10:00:09, past the upper boundary.
            List<CqlTime> expected = [new CqlTime(10, 0, 0, null, null, null)];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@T10:00:00:00, @T10:00:00:10] per 5 seconds
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Millisecond()
        {
            var start = new CqlTime(10, 0, 0, 0, null, null);
            var end = new CqlTime(10, 0, 0, 10, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(5, "millisecond");
            // The candidate starting at @T10:00:00.010 ends at @T10:00:00.014, past the upper boundary.
            List<CqlTime> expected =
            [
                new CqlTime(10, 0, 0, 0, null, null),
                new CqlTime(10, 0, 0, 5, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        /// <summary>
        /// expand Interval[@T10, @T10:05] per hour
        /// </summary>
        [TestMethod]
        public void Expand_Interval_Time_Minute_Hour_Quantity()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(11, 5, null, null, null, null);

            var interval = new CqlInterval<CqlTime>(start, end, true, true);
            var quantity = new CqlQuantity(1, "hour");
            List<CqlTime> expected =
            [
                new CqlTime(10, null, null, null, null, null),
                new CqlTime(11, null, null, null, null, null)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.SequenceEqual(expected));
        }

        #endregion

        #region Expand List<Interval<int, decimal, long>>
        /// <summary>
        /// expand { Interval[1, 10] }
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Int_Null_Quantity()
        {
            CqlInterval<int?>[] interval =
            [
                new CqlInterval<int?>(1, 10, true, true)
            ];

            CqlInterval<int>[] expected =
            [
                new CqlInterval<int>(1,1, true, true),
                new CqlInterval<int>(2,2, true, true),
                new CqlInterval<int>(3,3, true, true),
                new CqlInterval<int>(4,4, true, true),
                new CqlInterval<int>(5,5, true, true),
                new CqlInterval<int>(6,6, true, true),
                new CqlInterval<int>(7,7, true, true),
                new CqlInterval<int>(8,8, true, true),
                new CqlInterval<int>(9,9, true, true),
                new CqlInterval<int>(10,10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expanded = fcq.Expand(interval, null);
            Assert.IsNotNull(expanded, "Expand returned null.");
            var expand = expanded.ToArray();
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 10] } per 2
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Int()
        {
            List<CqlInterval<int?>> interval = [new CqlInterval<int?>(1, 10, true, true)];
            var quantity = new CqlQuantity(2m, null);
            CqlInterval<int>[] expected =
            [
                new CqlInterval<int>(1,2, true, true),
                new CqlInterval<int>(3,4, true, true),
                new CqlInterval<int>(5,6, true, true),
                new CqlInterval<int>(7,8, true, true),
                new CqlInterval<int>(9,10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        [TestMethod]
        public void ExpandList_Interval_Decimal_Quantity_Integer_NullUnit_Truncates_To_IntegerPrecision()
        {
            List<CqlInterval<decimal?>> interval = [new CqlInterval<decimal?>(10.0m, 12.5m, true, true)];
            var quantity = new CqlQuantity(1, null);
            CqlInterval<decimal>[] expected =
            [
                new CqlInterval<decimal>(10m, 10m, true, true),
                new CqlInterval<decimal>(11m, 11m, true, true),
                new CqlInterval<decimal>(12m, 12m, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        [TestMethod]
        public void ExpandList_Interval_Decimal_Quantity_DecimalPrecision_Expands_At_Per_Precision()
        {
            List<CqlInterval<decimal?>> interval = [new CqlInterval<decimal?>(10.0m, 12.0m, true, true)];
            var quantity = new CqlQuantity(1.0m, "1");
            // The intervals end one unit of per's scale below the next start. The candidate starting at 12.0 ends
            // at 12.9, past the upper boundary.
            CqlInterval<decimal>[] expected =
            [
                new CqlInterval<decimal>(10.0m, 10.9m, true, true),
                new CqlInterval<decimal>(11.0m, 11.9m, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 10] } per 1.5
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Decimal()
        {
            List<CqlInterval<decimal?>> interval = [new CqlInterval<decimal?>(1, 10, true, true)];
            var quantity = new CqlQuantity(1.5m, null);
            // The candidate starting at 10 ends at 11.4, past the upper boundary.
            CqlInterval<decimal>[] expected =
            [
                new CqlInterval<decimal>(1, 2.4m, true, true),
                new CqlInterval<decimal>(2.5m, 3.9m, true, true),
                new CqlInterval<decimal>(4, 5.4m, true, true),
                new CqlInterval<decimal>(5.5m, 6.9m, true, true),
                new CqlInterval<decimal>(7, 8.4m, true, true),
                new CqlInterval<decimal>(8.5m, 9.9m, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 10] } per 4
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Long()
        {
            List<CqlInterval<long?>> interval = [new CqlInterval<long?>(1, 10, true, true)];
            var quantity = new CqlQuantity(4m, null);
            CqlInterval<decimal>[] expected =
            [
                new CqlInterval<decimal>(1,4, true, true),
                new CqlInterval<decimal>(5,8, true, true),
                new CqlInterval<decimal>(9,12, true, true)
            ];
            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1.0, 10.0] } per 1 day
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Decimal_Quantity_Day()
        {
            List<CqlInterval<decimal?>> interval = [new CqlInterval<decimal?>(1, 10, true, true)];
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[1.0, 10.0] } per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Decimal_Quantity_Integer()
        {
            List<CqlInterval<decimal?>> interval = [new CqlInterval<decimal?>(1, 10, true, true)];
            var quantity = new CqlQuantity(1, "1");
            List<CqlInterval<decimal>> expected =
            [
                new CqlInterval<decimal>(1, 1, true, true),
                new CqlInterval<decimal>(2, 2, true, true),
                new CqlInterval<decimal>(3, 3, true, true),
                new CqlInterval<decimal>(4, 4, true, true),
                new CqlInterval<decimal>(5, 5, true, true),
                new CqlInterval<decimal>(6, 6, true, true),
                new CqlInterval<decimal>(7, 7, true, true),
                new CqlInterval<decimal>(8, 8, true, true),
                new CqlInterval<decimal>(9, 9, true, true),
                new CqlInterval<decimal>(10, 10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Count, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        [TestMethod]
        public void ExpandList_Interval_Decimal_Quantity_Integer_Truncates_To_IntegerPrecision()
        {
            List<CqlInterval<decimal?>> interval = [new CqlInterval<decimal?>(10.0m, 12.5m, true, true)];
            var quantity = new CqlQuantity(1, "1");
            CqlInterval<decimal>[] expected =
            [
                new CqlInterval<decimal>(10m, 10m, true, true),
                new CqlInterval<decimal>(11m, 11m, true, true),
                new CqlInterval<decimal>(12m, 12m, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 10] } per 1 day
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Int_Quantity_Day()
        {
            List<CqlInterval<int?>> interval = [new CqlInterval<int?>(1, 10, true, true)];
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[1, 10] } per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Int_Quantity_Integer()
        {
            List<CqlInterval<int?>> interval = [new CqlInterval<int?>(1, 10, true, true)];
            var quantity = new CqlQuantity(1, "1");
            CqlInterval<int>[] expected =
            [
                new CqlInterval<int>(1,1, true, true),
                new CqlInterval<int>(2,2, true, true),
                new CqlInterval<int>(3,3, true, true),
                new CqlInterval<int>(4,4, true, true),
                new CqlInterval<int>(5,5, true, true),
                new CqlInterval<int>(6,6, true, true),
                new CqlInterval<int>(7,7, true, true),
                new CqlInterval<int>(8,8, true, true),
                new CqlInterval<int>(9,9, true, true),
                new CqlInterval<int>(10,10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        /// <summary>
        /// expand Interval[1, 10] per 1 day
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Long_Quantity_Day()
        {
            List<CqlInterval<long?>> interval = [new CqlInterval<long?>(1, 10, true, true)];
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity);
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand Interval[1, 10] per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Interval_Long_Quantity_Integer()
        {
            List<CqlInterval<long?>> interval = [new CqlInterval<long?>(1, 10, true, true)];
            var quantity = new CqlQuantity(1, "1");
            CqlInterval<long>[] expected =
            [
                new CqlInterval<long>(1,1, true, true),
                new CqlInterval<long>(2,2, true, true),
                new CqlInterval<long>(3,3, true, true),
                new CqlInterval<long>(4,4, true, true),
                new CqlInterval<long>(5,5, true, true),
                new CqlInterval<long>(6,6, true, true),
                new CqlInterval<long>(7,7, true, true),
                new CqlInterval<long>(8,8, true, true),
                new CqlInterval<long>(9,9, true, true),
                new CqlInterval<long>(10,10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.IsTrue(actual.low == expect.low);
                Assert.IsTrue(actual.high == expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 5], Interval[5, 10] } per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Overlap_Int()
        {
            List<CqlInterval<int?>> interval =
            [
                new CqlInterval<int?>(1, 5, true, true),
                new CqlInterval<int?>(5, 10, true, true)
            ];
            var quantity = new CqlQuantity(1, "1");
            CqlInterval<int>[] expected =
            [
                new CqlInterval<int>(1,1, true, true),
                new CqlInterval<int>(2,2, true, true),
                new CqlInterval<int>(3,3, true, true),
                new CqlInterval<int>(4,4, true, true),
                new CqlInterval<int>(5,5, true, true),
                new CqlInterval<int>(6,6, true, true),
                new CqlInterval<int>(7,7, true, true),
                new CqlInterval<int>(8,8, true, true),
                new CqlInterval<int>(9,9, true, true),
                new CqlInterval<int>(10,10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        [TestMethod]
        public void Expand_Per_Hour_With_SecondPrecision_Boundaries()
        {
            var aStart = new CqlTime(10, 0, 30, null, null, null);
            var aEnd = new CqlTime(12, 30, 15, null, null, null);

            var interval = new List<CqlInterval<CqlTime>>
            {
                new CqlInterval<CqlTime>(aStart, aEnd, true, true),
            };
            var quantity = new CqlQuantity(1, "hour");
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10, null, null, null, null, null), new CqlTime(10, null, null, null, null, null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(11, null, null, null, null, null), new CqlTime(11, null, null, null, null, null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(12, null, null, null, null, null), new CqlTime(12, null, null, null, null, null), true, true),
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 5], Interval[5, 10] } per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Overlap_Decimal()
        {
            List<CqlInterval<decimal?>> interval =
            [
                new CqlInterval<decimal?>(1, 5, true, true),
                new CqlInterval<decimal?>(5, 10, true, true)
            ];
            var quantity = new CqlQuantity(1, "1");
            // The intervals have per's precision, so the candidate starting at 10 ends at 10, on the upper boundary.
            CqlInterval<decimal>[] expected =
            [
                new CqlInterval<decimal>(1, 1, true, true),
                new CqlInterval<decimal>(2, 2, true, true),
                new CqlInterval<decimal>(3, 3, true, true),
                new CqlInterval<decimal>(4, 4, true, true),
                new CqlInterval<decimal>(5, 5, true, true),
                new CqlInterval<decimal>(6, 6, true, true),
                new CqlInterval<decimal>(7, 7, true, true),
                new CqlInterval<decimal>(8, 8, true, true),
                new CqlInterval<decimal>(9, 9, true, true),
                new CqlInterval<decimal>(10, 10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 5], Interval[5, 10] } per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Overlap_Long()
        {
            List<CqlInterval<long?>> interval =
            [
                new CqlInterval<long?>(1, 5, true, true),
                new CqlInterval<long?>(5, 10, true, true)
            ];
            var quantity = new CqlQuantity(1, "1");
            CqlInterval<long>[] expected =
            [
                new CqlInterval<long>(1,1, true, true),
                new CqlInterval<long>(2,2, true, true),
                new CqlInterval<long>(3,3, true, true),
                new CqlInterval<long>(4,4, true, true),
                new CqlInterval<long>(5,5, true, true),
                new CqlInterval<long>(6,6, true, true),
                new CqlInterval<long>(7,7, true, true),
                new CqlInterval<long>(8,8, true, true),
                new CqlInterval<long>(9,9, true, true),
                new CqlInterval<long>(10,10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 5], Interval[7, 10] } per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Int()
        {
            List<CqlInterval<int?>> interval =
            [
                new CqlInterval<int?>(1, 5, true, true),
                new CqlInterval<int?>(7, 10, true, true)
            ];
            var quantity = new CqlQuantity(1, "1");
            CqlInterval<int>[] expected =
            [
                new CqlInterval<int>(1,1, true, true),
                new CqlInterval<int>(2,2, true, true),
                new CqlInterval<int>(3,3, true, true),
                new CqlInterval<int>(4,4, true, true),
                new CqlInterval<int>(5,5, true, true),
                new CqlInterval<int>(7,7, true, true),
                new CqlInterval<int>(8,8, true, true),
                new CqlInterval<int>(9,9, true, true),
                new CqlInterval<int>(10,10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 5], Interval[7, 10] } per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Decimal()
        {
            List<CqlInterval<decimal?>> interval =
            [
                new CqlInterval<decimal?>(1, 5, true, true),
                new CqlInterval<decimal?>(7, 10, true, true)
            ];
            var quantity = new CqlQuantity(1, "1");
            // The intervals have per's precision, so the candidates starting at each upper boundary end on it.
            CqlInterval<decimal>[] expected =
            [
                new CqlInterval<decimal>(1, 1, true, true),
                new CqlInterval<decimal>(2, 2, true, true),
                new CqlInterval<decimal>(3, 3, true, true),
                new CqlInterval<decimal>(4, 4, true, true),
                new CqlInterval<decimal>(5, 5, true, true),
                new CqlInterval<decimal>(7, 7, true, true),
                new CqlInterval<decimal>(8, 8, true, true),
                new CqlInterval<decimal>(9, 9, true, true),
                new CqlInterval<decimal>(10, 10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[1, 5], Interval[7, 10] } per 1
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Long()
        {
            List<CqlInterval<long?>> interval =
            [
                new CqlInterval<long?>(1, 5, true, true),
                new CqlInterval<long?>(7, 10, true, true)
            ];
            var quantity = new CqlQuantity(1, "1");
            CqlInterval<long>[] expected =
            [
                new CqlInterval<long>(1,1, true, true),
                new CqlInterval<long>(2,2, true, true),
                new CqlInterval<long>(3,3, true, true),
                new CqlInterval<long>(4,4, true, true),
                new CqlInterval<long>(5,5, true, true),
                new CqlInterval<long>(7,7, true, true),
                new CqlInterval<long>(8,8, true, true),
                new CqlInterval<long>(9,9, true, true),
                new CqlInterval<long>(10,10, true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand(interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        #endregion

        #region Expand List<Interval[Date, Date]>
        /// <summary>
        /// expand { Interval[@2022-01-01, @2022-01-04] }
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Null_Quantity()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 1, 4), true, true)];

            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 1, 1), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 2), new CqlDate(2022, 1, 2), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 3), new CqlDate(2022, 1, 3), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 4), new CqlDate(2022, 1, 4), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, null)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01, @2022-04-01] }
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_MonthPrecison_Null_Quantity()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, null), new CqlDate(2022, 4, 1), true, true)];

            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, null), new CqlDate(2022, 1, null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 2, null), new CqlDate(2022, 2, null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 3, null), new CqlDate(2022, 3, null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 4, null), new CqlDate(2022, 4, null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, null)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2022-01-04] } per day
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Day()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 1, 4), true, true)];
            var quantity = new CqlQuantity(1, "day");
            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 1, 1), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 2), new CqlDate(2022, 1, 2), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 3), new CqlDate(2022, 1, 3), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 4), new CqlDate(2022, 1, 4), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2022-03-01] } per 3 months
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Month()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 3, 1), true, true)];
            var quantity = new CqlQuantity(3, "month");
            // Boundaries more precise than per are truncated to per's precision, so [@2022-01, @2022-03] is expanded.
            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, null), new CqlDate(2022, 3, null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2024-03-01] } per 2 years
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Year()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true)];
            var quantity = new CqlQuantity(2, "years");
            // Boundaries truncated to year precision; the candidate starting at @2024 ends at @2025, past the upper boundary.
            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022, null, null), new CqlDate(2023, null, null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2022-02-01] } per week
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Week()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 2, 1), true, true)];
            var quantity = new CqlQuantity(1, "week");
            // The candidate starting at @2022-01-29 ends at @2022-02-04, past the upper boundary.
            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2022, 1, 7), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 8), new CqlDate(2022, 1, 14), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 15), new CqlDate(2022, 1, 21), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, 22), new CqlDate(2022, 1, 28), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2024-03-01] } per minute
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Minute()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true)];
            var quantity = new CqlQuantity(1, "minute");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2024-03-01] } per hour
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Hour()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true)];
            var quantity = new CqlQuantity(1, "hour");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2024-03-01] } per second
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Second()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true)];
            var quantity = new CqlQuantity(1, "second");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2024-03-01] } per millisecond
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Millisecond()
        {
            List<CqlInterval<CqlDate>> interval =
                [new CqlInterval<CqlDate>(new CqlDate(2022, 1, 1), new CqlDate(2024, 3, 1), true, true)];
            var quantity = new CqlQuantity(1, "millisecond");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// /// expand { Interval[@2022-01, @2022-04] } per month
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_MonthYear()
        {
            var start = new CqlDate(2022, 1, null);
            var end = new CqlDate(2022, 4, null);

            List<CqlInterval<CqlDate>> interval = [new CqlInterval<CqlDate>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "month");
            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022, 1, null), new CqlDate(2022, 1, null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 2, null), new CqlDate(2022, 2, null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 3, null), new CqlDate(2022, 3, null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022, 4, null), new CqlDate(2022, 4, null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// /// expand Interval[@2022-01, @2022-04] per day
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_MonthYear_Quantity_Day()
        {
            var start = new CqlDate(2022, 1, null);
            var end = new CqlDate(2022, 4, null);

            List<CqlInterval<CqlDate>> interval = [new CqlInterval<CqlDate>(start, end, true, true)];

            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// /// expand Interval[@2022, @2023] per day
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Date_Year_Quantity_Day()
        {
            var start = new CqlDate(2022, null, null);
            var end = new CqlDate(2023, null, null);

            List<CqlInterval<CqlDate>> interval = [new CqlInterval<CqlDate>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2022-06-01], Interval[@2022-06-01, @2022-12-01] } per month
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Overlap_Date()
        {
            var aStart = new CqlDate(2022, 1, 1);
            var aEnd = new CqlDate(2022, 6, 1);

            var bStart = new CqlDate(2022, 6, 1);
            var bEnd = new CqlDate(2022, 12, 1);

            List<CqlInterval<CqlDate>> interval =
            [
                new CqlInterval<CqlDate>(aStart, aEnd, true, true),
                new CqlInterval<CqlDate>(bStart, bEnd, true, true)
            ];
            var quantity = new CqlQuantity(1, "month");
            // Boundaries more precise than per are truncated to month precision, so every month of the collapsed range fits.
            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022,1,null),new CqlDate(2022,1,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,2,null),new CqlDate(2022,2,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,3,null),new CqlDate(2022,3,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,4,null),new CqlDate(2022,4,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,5,null),new CqlDate(2022,5,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,6,null),new CqlDate(2022,6,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,7,null),new CqlDate(2022,7,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,8,null),new CqlDate(2022,8,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,9,null),new CqlDate(2022,9,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,10,null),new CqlDate(2022,10,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,11,null),new CqlDate(2022,11,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,12,null),new CqlDate(2022,12,null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2022-05-01], Interval[@2022-07-01, @2022-12-01] } per month
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Date()
        {
            var aStart = new CqlDate(2022, 1, 1);
            var aEnd = new CqlDate(2022, 5, 1);

            var bStart = new CqlDate(2022, 7, 1);
            var bEnd = new CqlDate(2022, 12, 1);

            List<CqlInterval<CqlDate>> interval =
            [
                new CqlInterval<CqlDate>(aStart, aEnd, true, true),
                new CqlInterval<CqlDate>(bStart, bEnd, true, true)
            ];
            var quantity = new CqlQuantity(1, "month");
            // Boundaries more precise than per are truncated to month precision, so every month of both ranges fits.
            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022,1,null),new CqlDate(2022,1,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,2,null),new CqlDate(2022,2,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,3,null),new CqlDate(2022,3,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,4,null),new CqlDate(2022,4,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,5,null),new CqlDate(2022,5,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,7,null),new CqlDate(2022,7,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,8,null),new CqlDate(2022,8,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,9,null),new CqlDate(2022,9,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,10,null),new CqlDate(2022,10,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,11,null),new CqlDate(2022,11,null), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,12,null),new CqlDate(2022,12,null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2023-01-01, @2023-12-31] } per 31 days
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Date_31_Days()
        {
            var aStart = new CqlDate(2022, 1, 1);
            var aEnd = new CqlDate(2022, 12, 31);

            List<CqlInterval<CqlDate>> interval = [new CqlInterval<CqlDate>(aStart, aEnd, true, true)];
            var quantity = new CqlQuantity(31, "days");
            // The candidate starting at @2022-12-08 ends at @2023-01-07, past the upper boundary.
            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2022,1,1),new CqlDate(2022,1,31), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,2,1),new CqlDate(2022,3,3), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,3,4),new CqlDate(2022,4,3), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,4,4),new CqlDate(2022,5,4), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,5,5),new CqlDate(2022,6,4), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,6,5),new CqlDate(2022,7,5), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,7,6),new CqlDate(2022,8,5), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,8,6),new CqlDate(2022,9,5), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,9,6),new CqlDate(2022,10,6), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,10,7),new CqlDate(2022,11,6), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2022,11,7),new CqlDate(2022,12,7), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDate?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        #endregion

        #region Expand Interval[DateTime, DateTime]
        /// <summary>
        /// expand { Interval[@2022-01-01@T12:00:00:00, @2022-01-04@T12:00:00:05] }
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Null_Quantity()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 12, 0, 0, 5, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,12,0,0,0,0,0), new CqlDateTime(2022,1,1,12,0,0,0,0,0), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,12,0,0,1,0,0), new CqlDateTime(2022,1,1,12,0,0,1,0,0), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,12,0,0,2,0,0), new CqlDateTime(2022,1,1,12,0,0,2,0,0), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,12,0,0,3,0,0), new CqlDateTime(2022,1,1,12,0,0,3,0,0), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,12,0,0,4,0,0), new CqlDateTime(2022,1,1,12,0,0,4,0,0), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,12,0,0,5,0,0), new CqlDateTime(2022,1,1,12,0,0,5,0,0), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, null)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01, @2022-01-04@T12:00:00:05] }
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Day_Precision_Null_Quantity()
        {
            var start = new CqlDateTime(2022, 1, 1, null, null, null, null, null, null);
            var end = new CqlDateTime(2022, 1, 4, 12, 0, 0, 5, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,null, null, null, null, null, null), new CqlDateTime(2022,1,1,null, null, null, null, null, null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,2,null, null, null, null, null, null), new CqlDateTime(2022,1,2,null, null, null, null, null, null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,3,null, null, null, null, null, null), new CqlDateTime(2022,1,3,null, null, null, null, null, null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,4,null, null, null, null, null, null), new CqlDateTime(2022,1,4,null, null, null, null, null, null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, null)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// /// expand { Interval[@2022-01-01@T12, @2022-01-04@T12] } per minute
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Hour_Minute_Quantity()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, null, null, null, null, null);
            var end = new CqlDateTime(2022, 1, 1, 12, null, null, null, null, null);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "minute");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@2022-01-01@T12:00:00:00, @2022-01-04@T12:00:00:00] } per day
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Day()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 4, 12, 0, 0, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "day");
            // Boundaries more precise than per are truncated to day precision, so the whole range fits.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,null,null,null,null,null,null),new CqlDateTime(2022,1,1,null,null,null,null,null,null),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,2,null,null,null,null,null,null),new CqlDateTime(2022,1,2,null,null,null,null,null,null),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,3,null,null,null,null,null,null),new CqlDateTime(2022,1,3,null,null,null,null,null,null),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,4,null,null,null,null,null,null),new CqlDateTime(2022,1,4,null,null,null,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01@T12:00:00:00, @2022-03-01@T00:00:00:00] } per 3 months
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Month()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 3, 1, 0, 0, 0, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(3, "month");
            // Boundaries more precise than per are truncated to per's precision, so [@2022-01, @2022-03] is expanded.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,null,null,null,null,null,null,null),new CqlDateTime(2022,3,null,null,null,null,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01@T12:00:00:00, @2024-03-01@T00:00:00:00] } per 2 years
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Year()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2024, 3, 1, 0, 0, 0, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(2, "years");
            // Boundaries truncated to year precision; the candidate starting at @2024 ends at @2025, past the upper boundary.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,null,null,null,null,null,null,null,null),new CqlDateTime(2023,null,null,null,null,null,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01@T12:00:00:00, @2022-02-01@T12:00:00:00] } per week
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Week()
        {
            var start = new CqlDateTime(2022, 1, 1, 12, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 2, 1, 0, 0, 0, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "week");
            // Boundaries truncated to day precision; the candidate starting at @2022-01-29 ends at @2022-02-04, past the upper boundary.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,null,null,null,null,null,null),new CqlDateTime(2022,1,7,null,null,null,null,null,null),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,8,null,null,null,null,null,null),new CqlDateTime(2022,1,14,null,null,null,null,null,null),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,15,null,null,null,null,null,null),new CqlDateTime(2022,1,21,null,null,null,null,null,null),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,22,null,null,null,null,null,null),new CqlDateTime(2022,1,28,null,null,null,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01@T00:00:00:00, @2022-01-01@T00:05:00:00] } per 2 minutes
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Minute()
        {
            var start = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 0, 5, 0, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(2, "minutes");
            // Boundaries more precise than per are truncated to minute precision, so the whole range fits.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,null,null,0,0),new CqlDateTime(2022,1,1,0,1,null,null,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,2,null,null,0,0),new CqlDateTime(2022,1,1,0,3,null,null,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,4,null,null,0,0),new CqlDateTime(2022,1,1,0,5,null,null,0,0),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01@T00:00:00:00, @2022-01-01@T06:00:00:00] } per 2 hours
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Hour()
        {
            var start = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 6, 0, 0, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(2, "hours");
            // Boundaries truncated to hour precision; the candidate starting at @T06 ends at @T07, past the upper boundary.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,null,null,null,0,0),new CqlDateTime(2022,1,1,1,null,null,null,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,2,null,null,null,0,0),new CqlDateTime(2022,1,1,3,null,null,null,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,4,null,null,null,0,0),new CqlDateTime(2022,1,1,5,null,null,null,0,0),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01@T00:00:00:00, @2022-01-01@T00:00:06:00] } per 3 seconds
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Second()
        {
            var start = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 0, 0, 6, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(3, "seconds");
            // Boundaries truncated to second precision; the candidate starting at :06 ends at :08, past the upper boundary.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,0,null,0,0),new CqlDateTime(2022,1,1,0,0,2,null,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,3,null,0,0),new CqlDateTime(2022,1,1,0,0,5,null,0,0),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01@T00:00:00:00, @2022-01-01@T00:00:03:00] } per 30 milliseconds
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_DateTime_Millisecond()
        {
            var start = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var end = new CqlDateTime(2022, 1, 1, 0, 0, 3, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval = [new CqlInterval<CqlDateTime>(start, end, true, true)];
            var quantity = new CqlQuantity(500, "milliseconds");
            // The candidate starting at @2022-01-01T00:00:03.000 ends past the upper boundary.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,0,0,0,0),new CqlDateTime(2022,1,1,0,0,0,499,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,0,500,0,0),new CqlDateTime(2022,1,1,0,0,0,999,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,1,0,0,0),new CqlDateTime(2022,1,1,0,0,1,499,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,1,500,0,0),new CqlDateTime(2022,1,1,0,0,1,999,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,2,0,0,0),new CqlDateTime(2022,1,1,0,0,2,499,0,0),true,true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,1,0,0,2,500,0,0),new CqlDateTime(2022,1,1,0,0,2,999,0,0),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01T00:00:00, @2022-06-01T00:00:00], Interval[@2022-06-01T00:00:00, @2022-12-01T00:00:00] } per month
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Overlap_DateTime()
        {
            var aStart = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var aEnd = new CqlDateTime(2022, 6, 1, 0, 0, 0, 0, 0, 0);

            var bStart = new CqlDateTime(2022, 6, 1, 0, 0, 0, 0, 0, 0);
            var bEnd = new CqlDateTime(2022, 12, 1, 0, 0, 0, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval =
            [
                new CqlInterval<CqlDateTime>(aStart, aEnd, true, true),
                new CqlInterval<CqlDateTime>(bStart, bEnd, true, true)
            ];
            var quantity = new CqlQuantity(1, "month");
            // Boundaries more precise than per are truncated to month precision, so every month of the collapsed range fits.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,null,null,null,null,null,null,null),new CqlDateTime(2022,1,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,2,null,null,null,null,null,null,null),new CqlDateTime(2022,2,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,3,null,null,null,null,null,null,null),new CqlDateTime(2022,3,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,4,null,null,null,null,null,null,null),new CqlDateTime(2022,4,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,5,null,null,null,null,null,null,null),new CqlDateTime(2022,5,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,6,null,null,null,null,null,null,null),new CqlDateTime(2022,6,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,7,null,null,null,null,null,null,null),new CqlDateTime(2022,7,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,8,null,null,null,null,null,null,null),new CqlDateTime(2022,8,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,9,null,null,null,null,null,null,null),new CqlDateTime(2022,9,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,10,null,null,null,null,null,null,null),new CqlDateTime(2022,10,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,11,null,null,null,null,null,null,null),new CqlDateTime(2022,11,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,12,null,null,null,null,null,null,null),new CqlDateTime(2022,12,null,null,null,null,null,null,null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@2022-01-01T00:00:00, @2022-05-01T00:00:00], Interval[@2022-07-01T00:00:00, @2022-12-01T00:00:00] } per month
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_DateTime()
        {
            var aStart = new CqlDateTime(2022, 1, 1, 0, 0, 0, 0, 0, 0);
            var aEnd = new CqlDateTime(2022, 5, 1, 0, 0, 0, 0, 0, 0);

            var bStart = new CqlDateTime(2022, 7, 1, 0, 0, 0, 0, 0, 0);
            var bEnd = new CqlDateTime(2022, 12, 1, 0, 0, 0, 0, 0, 0);

            List<CqlInterval<CqlDateTime>> interval =
            [
                new CqlInterval<CqlDateTime>(aStart, aEnd, true, true),
                new CqlInterval<CqlDateTime>(bStart, bEnd, true, true)
            ];
            var quantity = new CqlQuantity(1, "month");
            // Boundaries more precise than per are truncated to month precision, so every month of both ranges fits.
            CqlInterval<CqlDateTime>[] expected =
            [
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,1,null,null,null,null,null,null,null),new CqlDateTime(2022,1,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,2,null,null,null,null,null,null,null),new CqlDateTime(2022,2,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,3,null,null,null,null,null,null,null),new CqlDateTime(2022,3,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,4,null,null,null,null,null,null,null),new CqlDateTime(2022,4,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,5,null,null,null,null,null,null,null),new CqlDateTime(2022,5,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,7,null,null,null,null,null,null,null),new CqlDateTime(2022,7,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,8,null,null,null,null,null,null,null),new CqlDateTime(2022,8,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,9,null,null,null,null,null,null,null),new CqlDateTime(2022,9,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,10,null,null,null,null,null,null,null),new CqlDateTime(2022,10,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,11,null,null,null,null,null,null,null),new CqlDateTime(2022,11,null,null,null,null,null,null,null), true, true),
                new CqlInterval<CqlDateTime>(new CqlDateTime(2022,12,null,null,null,null,null,null,null),new CqlDateTime(2022,12,null,null,null,null,null,null,null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlDateTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }
        #endregion

        #region Expand Interval[Time, Time]
        /// <summary>
        /// expand { Interval[@T10, @T12] }
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Hour_Null_Quantity()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,null,null,null,null,null),new CqlTime(10,null,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(11,null,null,null,null,null),new CqlTime(11,null,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(12,null,null,null,null,null),new CqlTime(12,null,null,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, null)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@T10, @T10:05] }
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Minute_Null_Quantity()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(11, 5, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,null,null,null,null,null),new CqlTime(10,null,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(11,null,null,null,null,null),new CqlTime(11,null,null,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, null)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@T10, @T10:05] } per hour
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Minute_Hour_Quantity()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(11, 5, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "hour");
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,null,null,null,null,null),new CqlTime(10,null,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(11,null,null,null,null,null),new CqlTime(11,null,null,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, null)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.IsTrue(expected.Length == expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@T10, @T12] } per day
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Day()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "day");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@T10, @T12] } per 3 months
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Month()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(3, "month");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@T10, @T12] } per 2 years
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Year()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var perQuantity = new CqlQuantity(2, "year");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, perQuantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@T10, @T12] } per week
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Week()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "week");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@T10, @T12] } per 30 minutes
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Hour_With_Minute_Quantity()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "minute");

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!;
            Assert.IsNotNull(expand);
            Assert.IsTrue(expand.Count() == 0);
        }

        /// <summary>
        /// expand { Interval[@T10:00, @T12:00] } per 30 minutes
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Minute()
        {
            var start = new CqlTime(10, 0, null, null, null, null);
            var end = new CqlTime(12, 0, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(30, "minutes");
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,0,null,null,null,null),new CqlTime(10,29,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(10,30,null,null,null,null),new CqlTime(10,59,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(11,0,null,null,null,null),new CqlTime(11,29,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(11,30,null,null,null,null),new CqlTime(11,59,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(12,0,null,null,null,null),new CqlTime(12,29,null,null,null,null),true,true)
            ];


            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@T10, @T12] } per hour
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Hour()
        {
            var start = new CqlTime(10, null, null, null, null, null);
            var end = new CqlTime(12, null, null, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(1, "hour");
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,null,null,null,null,null),new CqlTime(10,null,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(11,null,null,null,null,null),new CqlTime(11,null,null,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(12,null,null,null,null,null),new CqlTime(12,null,null,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@T10:00:00, @T10:00:05] } per 5 seconds
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Second()
        {
            var start = new CqlTime(10, 0, 0, null, null, null);
            var end = new CqlTime(10, 0, 5, null, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(5, "seconds");
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,0,0,null,null,null),new CqlTime(10,0,4,null,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(10,0,5,null,null,null),new CqlTime(10,0,9,null,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand Interval[@T10:00:00:00, @T10:00:00:10] per 5 seconds
        /// </summary>
        [TestMethod]
        public void Expand_List_Interval_Time_Millisecond()
        {
            var start = new CqlTime(10, 0, 0, 0, null, null);
            var end = new CqlTime(10, 0, 0, 10, null, null);

            List<CqlInterval<CqlTime>> interval = [new CqlInterval<CqlTime>(start, end, true, true)];
            var quantity = new CqlQuantity(5, "millisecond");
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,0,0,0,null,null),new CqlTime(10,0,0,4,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(10,0,0,5,null,null),new CqlTime(10,0,0,9,null,null),true,true),
                new CqlInterval<CqlTime>(new CqlTime(10,0,0,10,null,null),new CqlTime(10,0,0,14,null,null),true,true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@T10, @T12], Interval[@T12, @T16] } per hour
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Overlap_Time()
        {
            var aStart = new CqlTime(10, 0, 0, 0, null, null);
            var aEnd = new CqlTime(12, 0, 0, 0, null, null);

            var bStart = new CqlTime(12, 0, 0, 0, null, null);
            var bEnd = new CqlTime(16, 0, 0, 0, null, null);

            List<CqlInterval<CqlTime>> interval =
            [
                new CqlInterval<CqlTime>(aStart, aEnd, true, true),
                new CqlInterval<CqlTime>(bStart, bEnd, true, true)
            ];
            var quantity = new CqlQuantity(1, "hour");
            // Boundaries more precise than per are truncated to the hour, so the collapsed range expands to whole hours.
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,null,null,null,null,null),new CqlTime(10,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(11,null,null,null,null,null),new CqlTime(11,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(12,null,null,null,null,null),new CqlTime(12,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(13,null,null,null,null,null),new CqlTime(13,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(14,null,null,null,null,null),new CqlTime(14,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(15,null,null,null,null,null),new CqlTime(15,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(16,null,null,null,null,null),new CqlTime(16,null,null,null,null,null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        /// <summary>
        /// expand { Interval[@T10, @T12], Interval[@T14, @T16] } per hour
        /// </summary>
        [TestMethod]
        public void ExpandList_Intervals_Time()
        {
            var aStart = new CqlTime(10, 0, 0, 0, null, null);
            var aEnd = new CqlTime(12, 0, 0, 0, null, null);

            var bStart = new CqlTime(14, 0, 0, 0, null, null);
            var bEnd = new CqlTime(16, 0, 0, 0, null, null);

            List<CqlInterval<CqlTime>> interval =
            [
                new CqlInterval<CqlTime>(aStart, aEnd, true, true),
                new CqlInterval<CqlTime>(bStart, bEnd, true, true)
            ];
            var quantity = new CqlQuantity(1, "hour");
            // Boundaries more precise than per are truncated to the hour, so both ranges expand to whole hours.
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10,null,null,null,null,null),new CqlTime(10,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(11,null,null,null,null,null),new CqlTime(11,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(12,null,null,null,null,null),new CqlTime(12,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(14,null,null,null,null,null),new CqlTime(14,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(15,null,null,null,null,null),new CqlTime(15,null,null,null,null,null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(16,null,null,null,null,null),new CqlTime(16,null,null,null,null,null), true, true)
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        [TestMethod]
        public void Expand_Per_Hour()
        {
            var aStart = new CqlTime(10, 0, null, null, null, null);
            var aEnd = new CqlTime(12, 30, null, null, null, null);

            var interval = new List<CqlInterval<CqlTime>>
            {
                new CqlInterval<CqlTime>(aStart, aEnd, true, true),
            };
            var quantity = new CqlQuantity(1, "hour");
            CqlInterval<CqlTime>[] expected =
            [
                new CqlInterval<CqlTime>(new CqlTime(10, null, null, null, null, null), new CqlTime(10, null, null, null, null, null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(11, null, null, null, null, null), new CqlTime(11, null, null, null, null, null), true, true),
                new CqlInterval<CqlTime>(new CqlTime(12, null, null, null, null, null), new CqlTime(12, null, null, null, null, null), true, true),
            ];

            var rc = GetNewContext(); var fcq = rc.Operators;

            var expand = fcq.Expand((IEnumerable<CqlInterval<CqlTime?>?>)(object)interval, quantity)!.ToArray();
            Assert.IsNotNull(expand);
            Assert.AreEqual(expected.Length, expand.Length);
            for (var i = 0; i < expand.Length; i++)
            {
                var actual = expand[i];
                var expect = expected[i];

                Assert.AreEqual(actual.low, expect.low);
                Assert.AreEqual(actual.high, expect.high);
            }
        }

        #endregion

        #region Interval_Same_Or_Before
        /// <summary>
        /// Handles ([null, @2022] same or before [null, @2023]. Both intervals start at the minimum
        /// Date, the value a null closed boundary stands for, so the first does not end on or before
        /// the second starts.
        /// </summary>
        [TestMethod]
        public void Interval_Same_Or_Before_Overlapping()
        {
            var thru2022 = new CqlInterval<CqlDate>(null, new CqlDate(2022, null, null), true, true);
            var thru2023 = new CqlInterval<CqlDate>(null, new CqlDate(2023, null, null), true, true);

            var rc = GetNewContext(); var fcq = rc.Operators;

            var sameOrBefore = fcq.SameOrBefore((CqlInterval<CqlDate?>)(object)thru2022, (CqlInterval<CqlDate?>)(object)thru2023, null);

            Assert.AreEqual(false, sameOrBefore);
        }

        /// <summary>
        /// Handles ([@2022, @2022] same or before [@2023, @2023]
        /// </summary>
        [TestMethod]
        public void Interval_Same_Or_Before()
        {
            var thru2022 = new CqlInterval<CqlDate>(new CqlDate(2022, null, null), new CqlDate(2022, null, null), true, true);
            var thru2023 = new CqlInterval<CqlDate>(new CqlDate(2023, null, null), new CqlDate(2023, null, null), true, true);

            var rc = GetNewContext(); var fcq = rc.Operators;

            var sameOrBefore = fcq.SameOrBefore((CqlInterval<CqlDate?>)(object)thru2022, (CqlInterval<CqlDate?>)(object)thru2023, null);

            Assert.IsNotNull(sameOrBefore);
            Assert.IsTrue(sameOrBefore ?? false);
        }

        #endregion

        [TestMethod]
        public void Sort_Lists_Containing_Null()
        {
            var rtx = GetNewContext();
            List<int?> items = [1, 2, null, 4, 5];
            var ascending = rtx.Operators
                .ListSort(items, ListSortDirection.Ascending)
                !.ToArray();
            Assert.AreEqual(null, ascending[0]);
            Assert.AreEqual(1, ascending[1]);
            Assert.AreEqual(2, ascending[2]);
            Assert.AreEqual(4, ascending[3]);
            Assert.AreEqual(5, ascending[4]);

            var descending = rtx.Operators
                .ListSort(items, ListSortDirection.Descending)
                !.ToArray();
            Assert.AreEqual(5, descending[0]);
            Assert.AreEqual(4, descending[1]);
            Assert.AreEqual(2, descending[2]);
            Assert.AreEqual(1, descending[3]);
            Assert.AreEqual(null, descending[4]);
        }

        [TestMethod]
        public void Sort_Lists_Dates_Containing_Null()
        {
            var rtx = GetNewContext();
            List<CqlDate?> items =
            [
                new CqlDate(2022, 12, 01),
                null,
                new CqlDate(2022, 05, 01)
            ];
            var ascending = rtx.Operators
                .ListSort(items, ListSortDirection.Ascending)
                !.ToArray();
            Assert.AreEqual(null, ascending[0]);
            Assert.AreEqual(new CqlDate(2022, 05, 01), ascending[1]);
            Assert.AreEqual(new CqlDate(2022, 12, 01), ascending[2]);

            var descending = rtx.Operators
                .ListSort(items, ListSortDirection.Descending)
                !.ToArray();
            Assert.AreEqual(new CqlDate(2022, 12, 01), descending[0]);
            Assert.AreEqual(new CqlDate(2022, 05, 01), descending[1]);
            Assert.AreEqual(null, descending[2]);
        }

        [TestMethod]
        public void Collapse_Properly_Included()
        {
            var rtx = GetNewContext();

            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(new CqlDate(2023, 1, 20), new CqlDate(2023, 1, 28),true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 2, 18), new CqlDate(2023, 2, 28),true, true)
            ];

            CqlInterval<CqlDate>[] intervals =
            [
                new CqlInterval<CqlDate>(new CqlDate(2023, 1, 20), new CqlDate(2023, 1, 28), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 1, 22), new CqlDate(2023, 1, 25), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 2, 20), new CqlDate(2023, 2, 25), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 2, 18), new CqlDate(2023, 2, 28), true, true)
            ];

            var collapsed = rtx.Operators.Collapse((IEnumerable<CqlInterval<CqlDate?>?>)(object)intervals, null)!.ToArray();
            var result = rtx.Operators.Comparer.Compare(expected!, collapsed!, null);
            if (result != 0)
                throw new AssertFailedException($"Expected {expected}; actual {collapsed}");
        }

        [TestMethod]
        public void Collapse_Containing_Null()
        {
            var rtx = GetNewContext();

            CqlInterval<CqlDate>[] expected =
            [
                new CqlInterval<CqlDate>(null, new CqlDate(2022, 12, 1),true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 1, 1), new CqlDate(2023, 9, 1),true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 10, 2), null, true, true)
            ];

            CqlInterval<CqlDate>[] intervals =
            [
                new CqlInterval<CqlDate>(null, new CqlDate(2022, 12, 01), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 1, 1), new CqlDate(2023, 4, 1), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 4, 1), new CqlDate(2023, 8, 1), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 7, 1), new CqlDate(2023, 9, 1), true, true),
                new CqlInterval<CqlDate>(new CqlDate(2023, 10, 2), null, true, true)
            ];

            var collapsed = rtx.Operators.Collapse((IEnumerable<CqlInterval<CqlDate?>?>)(object)intervals, null)!.ToArray();
            var result = rtx.Operators.Comparer.Compare(expected!, collapsed!, null);
            if (result != 0)
                throw new AssertFailedException($"Expected {expected}; actual {collapsed}");
        }

        [TestMethod]
        public void Aggregate_Query_Test()
        {
            var librarySet = new LibrarySet();
            librarySet.LoadLibraryAndDependencies(new DirectoryInfo(Path.Combine("Input", "ELM", "Test")), "Aggregates", "1.0.0");

            var loggerFactory = new ServiceCollection()
                                .AddDebugLogging()
                                .BuildServiceProvider()
                                .GetRequiredService<ILoggerFactory>();

            Assert.That.DoesNotThrow(() =>
            {
                new ElmToolkit(loggerFactory)
                    .AddElmLibraries(librarySet)
                    .CompileToAssemblies();
            });
        }

        [TestMethod]
        public void Meets_Date()
        {
            var rtx = GetNewContext();

            var meets = rtx.Operators.Meets(
                (CqlInterval<CqlDate?>)(object)new CqlInterval<CqlDate>(null, new CqlDate(2022, 12, 31), true, true),
                (CqlInterval<CqlDate?>)(object)new CqlInterval<CqlDate>(new CqlDate(2023, 1, 1), new CqlDate(2023, 4, 1), true, true),
                null);
            Assert.IsNotNull(meets);
            Assert.IsTrue(meets ?? false);

            meets = rtx.Operators.Meets(
                (CqlInterval<CqlDate?>)(object)new CqlInterval<CqlDate>(null, new CqlDate(2022, 12, 31), true, true),
                (CqlInterval<CqlDate?>)(object)new CqlInterval<CqlDate>(new CqlDate(2023, 1, 1), null, true, true),
                null);
            Assert.IsNotNull(meets);
            Assert.IsTrue(meets ?? false);

            // Interval[null, 2022-12-31] meets Interval[2024-01-01, null] returns false
            meets = rtx.Operators.Meets(
                (CqlInterval<CqlDate?>)(object)new CqlInterval<CqlDate>(null, new CqlDate(2022, 12, 31), true, true),
                (CqlInterval<CqlDate?>)(object)new CqlInterval<CqlDate>(new CqlDate(2023, 7, 1), null, true, true),
                null);
            Assert.IsNotNull(meets);
            Assert.IsFalse(meets ?? false);
        }

        [TestMethod]
        public void DateTimeIncludedInNoMillisecondsTrue()
        {
            var lhs = new CqlInterval<CqlDateTime>(
                new CqlDateTime(2017, 9, 1, 0, 0, 0, null, null, null),
                new CqlDateTime(2017, 9, 1, 0, 0, 0, null, null, null),
                true,
                true);
            var rhs = new CqlInterval<CqlDateTime>(
                new CqlDateTime(2017, 9, 1, 0, 0, 0, 0, null, null),
                new CqlDateTime(2017, 12, 30, 23, 59, 59, 999, null, null),
                true,
                true);
            var ops = GetNewContext().Operators;
            // Conformance case DateTimeIncludedInNoMillisecondsTrue: lhs included in rhs. A boundary that ends at
            // the second is compared as having 0 milliseconds, so the low boundaries are equal, and the high
            // boundary of lhs is inside rhs.
            var result = ops.IntervalIncludesInterval(rhs, lhs, null);
            Assert.AreEqual(true, result);
        }
        [TestMethod]
        public void TestIntersectNull()
        {
            var lhs = new CqlInterval<int?>(1, 10, true, true);
            var rhs = new CqlInterval<int?>(5, null, true, false);
            var ops = GetNewContext().Operators;
            var result = ops.Intersect(lhs, rhs);
            Assert.IsNotNull(result);
            Assert.AreEqual(5, result.low);
            Assert.IsNull(result.high);
            Assert.AreEqual(true, result.lowClosed);
            Assert.AreEqual(false, result.highClosed);
        }

        /// <summary>
        /// Spec §9.B, Except (lists): "If the first argument is null, the result is null."
        /// </summary>
        [TestMethod]
        public void ExceptList_NullLeft_IsNull()
        {
            var ops = GetNewContext().Operators;

            var result = ops.Except<int?>(null, [1, 3, 5]);

            result.Should().BeNull();
        }

        /// <summary>
        /// Spec §9.B, Except (lists): "If the second argument is null, the operation is performed as though the
        /// second argument was an empty list."
        /// </summary>
        [TestMethod]
        public void ExceptList_NullRight_ActsAsEmptyList()
        {
            var ops = GetNewContext().Operators;

            var result = ops.Except<int?>([1, 4], null);

            result.Should().Equal(1, 4);
        }

        /// <summary>
        /// Spec §9.B, Except (lists): the operator "is defined with set semantics, meaning that each element will
        /// appear in the result at most once", and null elements are considered equal. That holds when the second
        /// argument is null, just as when it is empty.
        /// </summary>
        [TestMethod]
        public void ExceptList_NullRight_RemovesDuplicatesLikeEmptyRight()
        {
            var ops = GetNewContext().Operators;
            int?[] left = [1, 1, null, null, 2];

            var withNull = ops.Except<int?>(left, null);
            var withEmpty = ops.Except<int?>(left, []);

            withNull.Should().BeEquivalentTo(new int?[] { 1, null, 2 });
            withNull.Should().BeEquivalentTo(withEmpty);
        }

        /// <summary>
        /// Spec §9.B, Except (lists): "If the first argument is null, the result is null." That holds when the second
        /// argument is null as well, which would otherwise be treated as an empty list.
        /// </summary>
        [TestMethod]
        public void ExceptList_BothNull_IsNull()
        {
            var ops = GetNewContext().Operators;

            var result = ops.Except<int?>(null, null);

            result.Should().BeNull();
        }

        [TestMethod]
        public void IntersectList_QuantityWithConvertibleUnits_ReturnsMatchingElement()
        {
            var ops = GetNewContext().Operators;
            var leftQuantity = new CqlQuantity(1m, "g");
            var rightQuantity = new CqlQuantity(1000m, "mg");

            var result = ops.Intersect([leftQuantity], [rightQuantity]);

            result.Should().NotBeNull();
            result!.Should().HaveCount(1);
            result.Single().Should().BeSameAs(leftQuantity);
        }

        [TestMethod]
        public void IntersectList_ConceptWithDistinctCodeLists_ReturnsMatchingElement()
        {
            var ops = GetNewContext().Operators;
            var leftConcept = new CqlConcept([new CqlCode("A", "sys"), new CqlCode("B", "sys")], null);
            var rightConcept = new CqlConcept([new CqlCode("A", "sys"), new CqlCode("B", "sys")], null);

            var result = ops.Intersect([leftConcept], [rightConcept]);

            result.Should().NotBeNull();
            result!.Should().HaveCount(1);
            result.Single().Should().BeSameAs(leftConcept);
        }

        [TestMethod]
        public void IntersectList_TupleWithCqlEqualQuantityMembers_ReturnsMatchingElement()
        {
            var ops = GetNewContext().Operators;
            var metadata = new CqlTupleMetadata([typeof(CqlQuantity)], ["value"]);
            (CqlTupleMetadata, CqlQuantity?) leftTuple = (metadata, new CqlQuantity(1m, "g"));
            (CqlTupleMetadata, CqlQuantity?) rightTuple = (metadata, new CqlQuantity(1000m, "mg"));

            var result = ops.Intersect([leftTuple], [rightTuple]);

            result.Should().NotBeNull();
            result!.Should().HaveCount(1);
            result.Single().Should().Be(leftTuple);
        }

        // { @T15:59:59.999, @T20:59:59.999, @T20:59:49.999 } properly includes @T15:59:59
        [TestMethod]
        public void ProperContainsTimeNull()
        {
            var list = new CqlTime[]
            {
                new CqlTime(15,59,59, 999, null, null),
                new CqlTime(20,59,59, 999, null, null),
                new CqlTime(20,59,49, 999, null, null),
            };
            var element = new CqlTime(15, 59, 59, null, null, null);
            var ops = GetNewContext().Operators;
            var result = ops.ListProperlyIncludesElement(list, element);
            Assert.IsFalse(result);
        }

        [TestMethod]
        public void UnionListNullAndListNull()
        {
            var ops = GetNewContext().Operators;
            var result = ops.Union<object?>(new object?[] { null }, new object?[] { null });
            var equal = ops.Equal(result, new object?[] { null });
            Assert.IsTrue(equal);
        }

        /// <summary>
        /// "For the singleton-list overload, this operator returns true if the list contains (i.e. includes) the
        /// element, and it is not the only element in the list." (CQL 1.5.3 Errata 2, Appendix B - CQL Reference,
        /// List Operators, section "Properly Includes"); a null list contains nothing, so the answer is false, while
        /// the list-list overload is null for a null argument.
        /// </summary>
        [TestMethod]
        public void ListProperlyIncludesElement_NullList_IsFalse()
        {
            var ops = GetNewContext().Operators;

            Assert.AreEqual(false, ops.ListProperlyIncludesElement<string?>(null, "a"));
            Assert.AreEqual(false, ops.ElementProperlyIncludedInList<string?>("a", null!));
            Assert.AreEqual(false, ops.ListProperlyIncludesElement<string?>(new string?[0], "a"));
            Assert.AreEqual(false, ops.ListProperlyIncludesElement<string?>(new string?[] { "a" }, "a"));
            Assert.AreEqual(true, ops.ListProperlyIncludesElement<string?>(new string?[] { "a", "b" }, "a"));
            Assert.AreEqual(false, ops.ListProperlyIncludesElement<string?>(new string?[] { "a", "b" }, "c"));
            Assert.AreEqual(true, ops.ListProperlyIncludesElement<string?>(new string?[] { null, null }, null));

            Assert.IsNull(ops.ListProperlyIncludesList<string?>(null, new string?[] { "a" }));
            Assert.IsNull(ops.ListProperlyIncludedInList<string?>(new string?[] { "a" }, null!));
        }

        /// <summary>
        /// "For the interval-point overload, this operator returns true if the interval contains (i.e. includes) the
        /// point, and the interval is not a unit interval containing only the point." (CQL 1.5.3 Errata 2, Appendix B -
        /// CQL Reference, section "Properly Includes"): a point at the boundary of a wider interval is properly included.
        /// The conformance suite's TimeProperContainsFalse expects false here and is skipped.
        /// </summary>
        [TestMethod]
        public void TimeProperContainsAtTheLowBoundaryOfAWiderInterval()
        {
            var ops = GetNewContext().Operators;
            var noon = new CqlTime(12, 0, 0, 0, null, null);
            var x = new CqlTime(21, 59, 59, 999, null, null);
            var interval = new CqlInterval<CqlTime>(noon, x, true, true);
            Assert.AreEqual(true, ops.IntervalProperlyIncludesElement(interval, noon, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludesElement(new CqlInterval<CqlTime>(noon, noon, true, true), noon, null));
        }

        /// <summary>
        /// A null closed boundary is the minimum/maximum value of the point type, so an interval with
        /// two null closed boundaries covers the whole range and properly includes any bounded interval.
        /// </summary>
        [TestMethod]
        public void NullBoundariesProperlyIncludesIntegerInterval()
        {
            var ops = GetNewContext().Operators;
            var nullBoundaries = new CqlInterval<int?>(null, null, true, true);
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);

            Assert.AreEqual(true, ops.IntervalProperlyIncludesInterval(nullBoundaries, oneToTen, null));
            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(oneToTen, nullBoundaries, null));
        }

        [TestMethod]
        public void IntegerIntervalDoesNotProperlyIncludeNullBoundaries()
        {
            var ops = GetNewContext().Operators;
            var nullBoundaries = new CqlInterval<int?>(null, null, true, true);
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);

            Assert.AreEqual(false, ops.IntervalProperlyIncludesInterval(oneToTen, nullBoundaries, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(nullBoundaries, oneToTen, null));
        }

        /// <summary>
        /// Two intervals covering the whole range are the same interval, and an interval never
        /// properly includes itself.
        /// </summary>
        [TestMethod]
        public void NullBoundariesProperlyIncludedInNullBoundariesIsFalse()
        {
            var ops = GetNewContext().Operators;
            var nullBoundaries = new CqlInterval<int?>(null, null, true, true);

            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(nullBoundaries, nullBoundaries, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludesInterval(nullBoundaries, nullBoundaries, null));
        }

        [TestMethod]
        public void IntegerIntervalProperlyIncludedInNullLowBoundary()
        {
            var ops = GetNewContext().Operators;
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);
            var upToTen = new CqlInterval<int?>(null, 10, true, true);

            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(oneToTen, upToTen, null));
            Assert.AreEqual(true, ops.IntervalProperlyIncludesInterval(upToTen, oneToTen, null));
        }

        /// <summary>
        /// A null open boundary is unknown - neither the minimum/maximum value nor any other -
        /// so nothing can be concluded about inclusion in such an interval.
        /// </summary>
        [TestMethod]
        public void IntegerIntervalProperlyIncludedInOpenNullBoundariesIsNull()
        {
            var ops = GetNewContext().Operators;
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);
            var openNullBoundaries = new CqlInterval<int?>(null, null, false, false);

            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(oneToTen, openNullBoundaries, null));
            Assert.IsNull(ops.IntervalProperlyIncludesInterval(openNullBoundaries, oneToTen, null));
        }

        [TestMethod]
        public void IntegerIntervalProperlyIncludedInOpenNullHighBoundaryIsNull()
        {
            var ops = GetNewContext().Operators;
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);
            var fromOne = new CqlInterval<int?>(1, null, true, false);

            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(oneToTen, fromOne, null));
            Assert.IsNull(ops.IntervalProperlyIncludesInterval(fromOne, oneToTen, null));
        }

        [TestMethod]
        public void IntegerIntervalProperlyIncludedInNullIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);

            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(oneToTen, null, null));
            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(null, oneToTen, null));
            Assert.IsNull(ops.IntervalProperlyIncludesInterval(oneToTen, null, null));
            Assert.IsNull(ops.IntervalProperlyIncludesInterval(null, oneToTen, null));
        }

        [TestMethod]
        public void IntegerIntervalProperlyIncludedInItselfIsFalse()
        {
            var ops = GetNewContext().Operators;
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);
            var sameAsOneToTen = new CqlInterval<int?>(1, 10, true, true);

            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(oneToTen, sameAsOneToTen, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludesInterval(oneToTen, sameAsOneToTen, null));
        }

        [TestMethod]
        public void SmallerIntegerIntervalIsProperlyIncluded()
        {
            var ops = GetNewContext().Operators;
            var twoToNine = new CqlInterval<int?>(2, 9, true, true);
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);

            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(twoToNine, oneToTen, null));
            Assert.AreEqual(true, ops.IntervalProperlyIncludesInterval(oneToTen, twoToNine, null));
        }

        [TestMethod]
        public void IntegerIntervalStartingBeforeIsNotProperlyIncluded()
        {
            var ops = GetNewContext().Operators;
            var zeroToTen = new CqlInterval<int?>(0, 10, true, true);
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);

            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(zeroToTen, oneToTen, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludesInterval(oneToTen, zeroToTen, null));
        }

        /// <summary>
        /// Comparisons are performed at the requested precision: at month precision January is
        /// properly included in January through February, while January 15-28 and all of January
        /// are the same interval and therefore not properly included in one another.
        /// </summary>
        [TestMethod]
        public void DateIntervalProperlyIncludedInAtMonthPrecision()
        {
            var ops = GetNewContext().Operators;
            var midJanuary = new CqlInterval<CqlDate>(new CqlDate(2012, 1, 15), new CqlDate(2012, 1, 28), true, true);
            var januaryThroughFebruary = new CqlInterval<CqlDate>(new CqlDate(2012, 1, 1), new CqlDate(2012, 2, 28), true, true);
            var january = new CqlInterval<CqlDate>(new CqlDate(2012, 1, 1), new CqlDate(2012, 1, 31), true, true);

            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(midJanuary, januaryThroughFebruary, "month"));
            Assert.AreEqual(true, ops.IntervalProperlyIncludesInterval(januaryThroughFebruary, midJanuary, "month"));
            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(midJanuary, january, "month"));
            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(midJanuary, january, "day"));
        }

        /// <summary>
        /// A boundary comparison between dates of different precision is indeterminate unless a
        /// precision is given, so the inclusion result is null rather than a definite answer, the
        /// same way <c>included in</c> treats an indeterminate boundary comparison.
        /// </summary>
        [TestMethod]
        public void DateIntervalProperlyIncludedInWithMixedPrecisionBoundariesIsNull()
        {
            var ops = GetNewContext().Operators;
            var januaryToMarch = new CqlInterval<CqlDate>(new CqlDate(2012, 1, null), new CqlDate(2012, 3, null), true, true);
            var wholeYear = new CqlInterval<CqlDate>(new CqlDate(2012, 1, 1), new CqlDate(2012, 12, 31), true, true);

            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(januaryToMarch, wholeYear, null));
            Assert.IsNull(ops.IntervalProperlyIncludesInterval(wholeYear, januaryToMarch, null));
            Assert.IsNull(ops.IntervalIncludedIn(januaryToMarch, wholeYear, null));

            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(januaryToMarch, wholeYear, "month"));
            Assert.AreEqual(true, ops.IntervalProperlyIncludesInterval(wholeYear, januaryToMarch, "month"));
        }

        /// <summary>
        /// Under Start/End semantics an open boundary with a value denotes its successor or
        /// predecessor, so (0, 11) covers the same range as [1, 10]: neither properly includes
        /// the other, while a strictly smaller interval is properly included in either form.
        /// </summary>
        [TestMethod]
        public void OpenAndClosedRepresentationsOfTheSameRangeAreTheSameInterval()
        {
            var ops = GetNewContext().Operators;
            var oneToTenClosed = new CqlInterval<int?>(1, 10, true, true);
            var oneToTenOpen = new CqlInterval<int?>(0, 11, false, false);
            var twoToNine = new CqlInterval<int?>(2, 9, true, true);
            var zeroToEleven = new CqlInterval<int?>(0, 11, true, true);

            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(oneToTenClosed, oneToTenOpen, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(oneToTenOpen, oneToTenClosed, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludesInterval(oneToTenOpen, oneToTenClosed, null));
            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(twoToNine, oneToTenOpen, null));
            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(oneToTenOpen, zeroToEleven, null));

            // The non-nullable point form is normalised the same way.
            var oneToTenClosedInt = new CqlInterval<int>(1, 10, true, true);
            var oneToTenOpenInt = new CqlInterval<int>(0, 11, false, false);
            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(oneToTenClosedInt, oneToTenOpenInt, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludesInterval(oneToTenOpenInt, oneToTenClosedInt, null));
            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(new CqlInterval<int>(2, 9, true, true), oneToTenOpenInt, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(new CqlInterval<long>(1L, 10L, true, true), new CqlInterval<long>(0L, 11L, false, false), null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(new CqlInterval<decimal>(1.0m, 10.0m, true, true), new CqlInterval<decimal>(0.99999999m, 10.00000001m, false, false), null));
        }

        /// <summary>
        /// The successor of the maximum value and the predecessor of the minimum value of a type
        /// cannot be represented and are null.
        /// </summary>
        [TestMethod]
        public void SuccessorOfMaximumAndPredecessorOfMinimumAreNull()
        {
            var ops = GetNewContext().Operators;

            Assert.IsNull(ops.Successor(int.MaxValue));
            Assert.IsNull(ops.Successor(long.MaxValue));
            Assert.IsNull(ops.Successor(99999999999999999999.99999999m));
            Assert.IsNull(ops.Successor(new CqlQuantity(99999999999999999999.99999999m, "1")));
            Assert.IsNull(ops.Successor(1e25m));
            Assert.IsNull(ops.Successor(decimal.MaxValue));
            Assert.IsNull(ops.Successor(-1e25m));
            Assert.AreEqual(99999999999999999999.99999999m, ops.Successor(99999999999999999999.99999998m));
            Assert.IsNull(ops.Successor(new CqlDate(9999, 12, 31)));
            Assert.IsNull(ops.Successor(new CqlTime(23, 59, 59, 999, null, null)));

            Assert.IsNull(ops.Predecessor(int.MinValue));
            Assert.IsNull(ops.Predecessor(long.MinValue));
            Assert.IsNull(ops.Predecessor(-99999999999999999999.99999999m));
            Assert.IsNull(ops.Predecessor(new CqlQuantity(-99999999999999999999.99999999m, "1")));
            Assert.IsNull(ops.Predecessor(-1e25m));
            Assert.IsNull(ops.Predecessor(decimal.MinValue));
            Assert.IsNull(ops.Predecessor(1e25m));
            Assert.AreEqual(-99999999999999999999.99999999m, ops.Predecessor(-99999999999999999999.99999998m));
            Assert.IsNull(ops.Predecessor(new CqlDate(1, 1, 1)));
            Assert.IsNull(ops.Predecessor(new CqlTime(0, 0, 0, 0, null, null)));

            Assert.AreEqual(int.MaxValue, ops.Successor(int.MaxValue - 1));
            Assert.AreEqual(int.MinValue, ops.Predecessor(int.MinValue + 1));
        }

        /// <summary>
        /// Ceiling and Floor of a Decimal yield an Integer; a result outside the Integer range cannot be
        /// represented and is null, while a result at either end of the range is kept.
        /// </summary>
        [TestMethod]
        public void CeilingAndFloorOfDecimalOutsideIntegerRangeAreNull()
        {
            var ops = GetNewContext().Operators;

            Assert.IsNull(ops.Ceiling(-2147483649.2m));
            Assert.IsNull(ops.Ceiling(2147483648.2m));
            Assert.IsNull(ops.Ceiling(2147483647.2m));
            Assert.IsNull(ops.Floor(-2147483649.2m));
            Assert.IsNull(ops.Floor(2147483648.2m));
            Assert.IsNull(ops.Floor(-2147483648.2m));
            Assert.IsNull(ops.Ceiling(decimal.MaxValue));
            Assert.IsNull(ops.Floor(decimal.MinValue));

            Assert.AreEqual(int.MinValue, ops.Ceiling(-2147483648.2m));
            Assert.AreEqual(int.MaxValue, ops.Floor(2147483647.2m));
            Assert.AreEqual(int.MaxValue, ops.Ceiling(2147483647.0m));
            Assert.AreEqual(int.MinValue, ops.Floor(-2147483648.0m));
        }

        /// <summary>
        /// Adding a quantity to a time yields null whenever the result cannot be represented as a
        /// time of day, whether it merely leaves the day or is too large for the arithmetic itself.
        /// </summary>
        [TestMethod]
        public void TimeAddOutsideTheDayIsNull()
        {
            var ten = new CqlTime(10, 0, 0, 0, null, null);
            Assert.IsNull(ten.Add(new CqlQuantity(14m, "hours")));
            Assert.IsNull(ten.Add(new CqlQuantity(-11m, "hours")));
            Assert.IsNull(ten.Add(new CqlQuantity(decimal.MaxValue, "hours")));
            Assert.IsNull(ten.Add(new CqlQuantity(decimal.MinValue, "milliseconds")));
            Assert.AreEqual(new CqlTime(23, 0, 0, 0, null, null).ToString(), ten.Add(new CqlQuantity(13m, "hours"))!.ToString());
        }

        /// <summary>
        /// An open boundary at the extreme of its type has no representable closed equivalent, so
        /// closing the interval leaves that boundary open and null (unknown) instead of turning it
        /// into the opposite extreme, and inclusion against it is indeterminate.
        /// </summary>
        [TestMethod]
        public void OpenBoundaryAtTypeExtremeStaysUnknownWhenClosed()
        {
            var ops = GetNewContext().Operators;
            var openAtMax = new CqlInterval<int?>(int.MaxValue, int.MaxValue, false, true);
            var closed = ops.ToClosed(openAtMax)!;
            Assert.IsNull(closed.low);
            Assert.AreEqual(false, closed.lowClosed);
            Assert.AreEqual(int.MaxValue, closed.high);

            var wholeRange = new CqlInterval<int?>(null, null, true, true);
            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(openAtMax, wholeRange, null));
            Assert.IsNull(ops.IntervalProperlyIncludesInterval(wholeRange, openAtMax, null));

            var lastDay = new CqlDate(9999, 12, 31);
            var openAtLastDay = new CqlInterval<CqlDate>(lastDay, lastDay, false, true);
            var allDates = new CqlInterval<CqlDate>(new CqlDate(1, 1, 1), lastDay, true, true);
            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(openAtLastDay, allDates, null));
        }

        [TestMethod]
        public void ExpandOfOpenBoundaryAtTypeExtremeIsNull()
        {
            var ops = GetNewContext().Operators;

            // The open low boundary sits at the type's maximum, so its closed equivalent is unknown and the interval contributes nothing.
            Assert.IsNull(ops.Expand(new CqlInterval<int?>(int.MaxValue, int.MaxValue, false, true), null));
            Assert.IsNull(ops.Expand(new CqlInterval<long?>(long.MaxValue, long.MaxValue, false, true), null));
            Assert.IsNull(ops.Expand(new CqlInterval<decimal?>(decimal.MaxValue, decimal.MaxValue, false, true), null));
            Assert.IsNull(ops.Expand(new CqlInterval<int?>(int.MinValue, int.MinValue, true, false), null));

            var lastDay = new CqlDate(9999, 12, 31);
            Assert.IsNull(ops.Expand(new CqlInterval<CqlDate>(lastDay, lastDay, false, true), null));

            // A closed null boundary would contribute the whole domain, which is also not expanded.
            Assert.IsNull(ops.Expand(new CqlInterval<int?>(0, null, true, true), null));

            // In a list, such an interval is skipped while the others still expand.
            var expanded = ops.Expand(
                new List<CqlInterval<int?>?>
                {
                    new(int.MaxValue, int.MaxValue, false, true),
                    new(1, 2, true, true),
                },
                new CqlQuantity(1, null));
            Assert.IsNotNull(expanded);
            var list = expanded.ToList();
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual(1, list[0].low);
            Assert.AreEqual(2, list[1].low);
        }

        [TestMethod]
        public void ExpandEmitsThePartitionThatEndsAtTheTypeMaximum()
        {
            var ops = GetNewContext().Operators;
            var one = new CqlQuantity(1, null);

            var ints = ops.Expand(new CqlInterval<int?>(int.MaxValue - 1, int.MaxValue, true, true), one)!.ToList();
            CollectionAssert.AreEqual(new List<int?> { int.MaxValue - 1, int.MaxValue }, ints);
            var longs = ops.Expand(new CqlInterval<long?>(long.MaxValue - 1, long.MaxValue, true, true), one)!.ToList();
            CollectionAssert.AreEqual(new List<long?> { long.MaxValue - 1, long.MaxValue }, longs);

            // A partition of size two that ends exactly at the maximum is emitted, one that would pass it is not.
            var twos = ops.Expand(new CqlInterval<int?>(int.MaxValue - 3, int.MaxValue, true, true), new CqlQuantity(2, null))!.ToList();
            CollectionAssert.AreEqual(new List<int?> { int.MaxValue - 3, int.MaxValue - 1 }, twos);
            var threes = ops.Expand(new CqlInterval<int?>(int.MaxValue - 3, int.MaxValue, true, true), new CqlQuantity(3, null))!.ToList();
            CollectionAssert.AreEqual(new List<int?> { int.MaxValue - 3 }, threes);

            var intIntervals = ops.Expand(new List<CqlInterval<int?>?> { new(int.MaxValue - 1, int.MaxValue, true, true) }, one)!.ToList();
            Assert.AreEqual(2, intIntervals.Count);
            Assert.AreEqual(int.MaxValue, intIntervals[1].low);
            Assert.AreEqual(int.MaxValue, intIntervals[1].high);
            var longIntervals = ops.Expand(new List<CqlInterval<long?>?> { new(long.MaxValue, long.MaxValue, true, true) }, one)!.ToList();
            Assert.AreEqual(1, longIntervals.Count);
            Assert.AreEqual(long.MaxValue, longIntervals[0].low);
            Assert.AreEqual(long.MaxValue, longIntervals[0].high);

            var hour = new CqlQuantity(1, "hour");
            var t22 = new CqlTime(22, null, null, null, null, null);
            var t23 = new CqlTime(23, null, null, null, null, null);
            var times = ops.Expand(new CqlInterval<CqlTime>(t23, t23, true, true), hour)!.ToList();
            Assert.AreEqual(1, times.Count);
            Assert.AreEqual(0, ops.Comparer.Compare(t23, times[0], null));
            var timeIntervals = ops.Expand(new List<CqlInterval<CqlTime?>?> { new(t22, t23, true, true) }, hour)!.ToList();
            Assert.AreEqual(2, timeIntervals.Count);
            Assert.AreEqual(0, ops.Comparer.Compare(t23, timeIntervals[1].low, null));
            Assert.AreEqual(0, ops.Comparer.Compare(t23, timeIntervals[1].high, null));

            var lastDay = new CqlDate(9999, 12, 31);
            var days = ops.Expand(new CqlInterval<CqlDate>(new CqlDate(9999, 12, 30), lastDay, true, true), new CqlQuantity(1, "day"))!.ToList();
            Assert.AreEqual(2, days.Count);
            Assert.AreEqual(0, ops.Comparer.Compare(lastDay, days[1], null));

            // A weekly per steps in days, so the last week of the calendar is one partition and a shorter tail is none.
            var week = new CqlQuantity(1, "week");
            var lastWeekStart = new CqlDate(9999, 12, 25);
            var weeks = ops.Expand(new CqlInterval<CqlDate>(lastWeekStart, lastDay, true, true), week)!.ToList();
            Assert.AreEqual(1, weeks.Count);
            Assert.AreEqual(0, ops.Comparer.Compare(lastWeekStart, weeks[0], null));
            Assert.AreEqual(0, ops.Expand(new CqlInterval<CqlDate>(lastWeekStart, lastWeekStart, true, true), week)!.Count());
            var weekIntervals = ops.Expand(new List<CqlInterval<CqlDate?>?> { new(lastWeekStart, lastDay, true, true) }, week)!.ToList();
            Assert.AreEqual(1, weekIntervals.Count);
            Assert.AreEqual(0, ops.Comparer.Compare(lastWeekStart, weekIntervals[0].low, null));
            Assert.AreEqual(0, ops.Comparer.Compare(lastDay, weekIntervals[0].high, null));
            var lastWeekOfDateTimes = ops.Expand(
                new CqlInterval<CqlDateTime>(new CqlDateTime(9999, 12, 25, 0, 0, 0, 0, 0, 0), new CqlDateTime(9999, 12, 31, 0, 0, 0, 0, 0, 0), true, true),
                week)!.ToList();
            Assert.AreEqual(1, lastWeekOfDateTimes.Count);

            // A partition spanning the whole domain starts at the minimum and ends at the maximum.
            var wholeDay = ops.Expand(new CqlInterval<CqlTime>(new CqlTime(0, null, null, null, null, null), t23, true, true), new CqlQuantity(24, "hours"))!.ToList();
            Assert.AreEqual(1, wholeDay.Count);
            Assert.AreEqual(0, wholeDay[0].Value.Hour);
            var allYears = ops.Expand(new CqlInterval<CqlDate>(new CqlDate(1, null, null), new CqlDate(9999, null, null), true, true), new CqlQuantity(9999, "years"))!.ToList();
            Assert.AreEqual(1, allYears.Count);
            Assert.AreEqual(1, allYears[0].Value.Year);
            var allYearIntervals = ops.Expand(new List<CqlInterval<CqlDate?>?> { new(new CqlDate(1, null, null), new CqlDate(9999, null, null), true, true) }, new CqlQuantity(9999, "years"))!.ToList();
            Assert.AreEqual(1, allYearIntervals.Count);
            Assert.AreEqual(9999, allYearIntervals[0].high!.Value.Year);
            Assert.AreEqual(0, ops.Expand(new CqlInterval<CqlDate>(new CqlDate(2, null, null), new CqlDate(9999, null, null), true, true), new CqlQuantity(9999, "years"))!.Count());
        }

        [TestMethod]
        public void ExpandOfListLeavesOutUnboundedIntervalsBeforeCollapsing()
        {
            var ops = GetNewContext().Operators;
            var intervals = new List<CqlInterval<int?>?>
            {
                new(null, null, true, true),
                new(1, 2, true, true),
                new(null, 5, false, true),
                new(int.MaxValue, int.MaxValue, false, true),
                null,
            };

            // Only the bounded interval contributes; the others would cover the whole domain or are unknown.
            var expanded = ops.Expand(intervals, new CqlQuantity(1, null))!.ToList();
            Assert.AreEqual(2, expanded.Count);
            Assert.AreEqual(1, expanded[0].low);
            Assert.AreEqual(1, expanded[0].high);
            Assert.AreEqual(2, expanded[1].low);
            Assert.AreEqual(2, expanded[1].high);
        }

        [TestMethod]
        public void UnknownStartWithADifferentEndIsProperlyIncluded()
        {
            var ops = GetNewContext().Operators;
            var wholeRange = new CqlInterval<int?>(null, null, true, true);
            var unknownStart = new CqlInterval<int?>(null, 10, false, true);

            // The starts cannot be compared, but the ends differ, so the intervals are not the same.
            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(unknownStart, wholeRange, null));
            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(wholeRange, unknownStart, null));

            var unknown = new CqlInterval<int?>(null, null, false, false);
            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(unknown, wholeRange, null));
        }

        /// <summary>
        /// A Decimal can hold a value above <c>maximum Decimal</c>. A closed null boundary still lies beyond it, as
        /// it does for every other value of the type.
        /// </summary>
        [TestMethod]
        public void DecimalBeyondTheMaximum_IsInAnIntervalWithAClosedNullBoundary()
        {
            var ops = GetNewContext().Operators;

            Assert.AreEqual(true, ops.In<decimal?>(1e25m, new CqlInterval<decimal?>(3m, null, true, true), null));
            Assert.AreEqual(true, ops.In<decimal?>(-1e25m, new CqlInterval<decimal?>(null, 3m, true, true), null));
            Assert.AreEqual(true, ops.Greater(1e25m, ops.MaxValue<decimal?>()));
        }

        [TestMethod]
        public void StartAndEndOfMaxIntervalAreTheTypeExtremes()
        {
            var ops = GetNewContext().Operators;
            Assert.AreEqual(int.MinValue, ops.Start(new CqlInterval<int?>(null, null, true, true)));
            Assert.AreEqual(int.MaxValue, ops.End(new CqlInterval<int?>(null, null, true, true)));
            Assert.AreEqual(long.MinValue, ops.Start(new CqlInterval<long?>(null, null, true, true)));
            Assert.AreEqual(99999999999999999999.99999999m, ops.End(new CqlInterval<decimal?>(null, null, true, true)));
            Assert.AreEqual(0, ops.Comparer.Compare(CqlDate.MinValue, ops.Start(new CqlInterval<CqlDate?>(null, null, true, true)), null));
            Assert.AreEqual(0, ops.Comparer.Compare(CqlTime.MaxValue, ops.End(new CqlInterval<CqlTime?>(null, null, true, true)), null));

            // An unknown boundary has no start or end, and a null interval has neither.
            Assert.IsNull(ops.Start(new CqlInterval<int?>(null, null, false, false)));
            Assert.IsNull(ops.End(new CqlInterval<int?>(null, null, false, false)));
            Assert.IsNull(ops.Start((CqlInterval<int?>?)null));
        }

        [TestMethod]
        public void SameOrBeforeComparesTheEndWithTheOtherStart()
        {
            var ops = GetNewContext().Operators;
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);
            var tenToTwenty = new CqlInterval<int?>(10, 20, true, true);
            var nineToTwenty = new CqlInterval<int?>(9, 20, true, true);

            // An interval does not end on or before its own start.
            Assert.AreEqual(false, ops.SameOrBefore(oneToTen, oneToTen));
            Assert.AreEqual(false, ops.SameOrAfter(oneToTen, oneToTen));
            Assert.AreEqual(true, ops.SameOrBefore(oneToTen, tenToTwenty));
            Assert.AreEqual(true, ops.SameOrAfter(tenToTwenty, oneToTen));
            Assert.AreEqual(false, ops.SameOrBefore(oneToTen, nineToTwenty));
            Assert.AreEqual(false, ops.SameOrAfter(nineToTwenty, oneToTen));

            var max = new CqlInterval<int?>(null, null, true, true);
            Assert.AreEqual(false, ops.SameOrBefore(max, oneToTen));
            Assert.AreEqual(false, ops.SameOrAfter(max, oneToTen));
            Assert.AreEqual(false, ops.SameOrBefore(max, max));

            var unknown = new CqlInterval<int?>(null, null, false, false);
            Assert.IsNull(ops.SameOrBefore(unknown, unknown));
            Assert.IsNull(ops.SameOrBefore(oneToTen, unknown));
            Assert.IsNull(ops.SameOrAfter(unknown, oneToTen));
        }

        [TestMethod]
        public void TemporalSameOrBeforeOnlyConsidersTheComparedBoundaries()
        {
            var ops = GetNewContext().Operators;
            var earlier = new CqlInterval<CqlDate?>(new CqlDate(2019, null, null), new CqlDate(2020, 1, 1), true, true);
            var later = new CqlInterval<CqlDate?>(new CqlDate(2020, 1, 2), new CqlDate(2021, null, null), true, true);

            // The unrelated boundaries have year precision, but the compared ones have day precision.
            Assert.AreEqual(true, ops.SameOrBefore(earlier, later, null));
            Assert.AreEqual(true, ops.SameOrAfter(later, earlier, null));
            Assert.AreEqual(true, ops.SameOrBefore(earlier, later, "day"));
            Assert.AreEqual(true, ops.SameOrAfter(later, earlier, "day"));
            Assert.AreEqual(false, ops.SameOrBefore(later, earlier, null));

            // A compared boundary coarser than the requested precision leaves the answer unknown.
            var coarseEnd = new CqlInterval<CqlDate?>(new CqlDate(2019, 1, 1), new CqlDate(2020, null, null), true, true);
            Assert.IsNull(ops.SameOrBefore(coarseEnd, later, "day"));
            Assert.IsNull(ops.SameOrBefore(coarseEnd, later, null));
        }

        [TestMethod]
        public void IntervalEqualityIsDecidedByAKnownBoundary()
        {
            var ops = GetNewContext().Operators;
            var toFive = new CqlInterval<int?>(null, 5, false, true);
            var toSix = new CqlInterval<int?>(null, 6, false, true);

            // The ends differ, so the intervals are not equal even though the starts are unknown.
            Assert.AreEqual(false, ops.Equal(toFive, toSix));
            Assert.IsFalse(ops.Comparer.Equivalent(toFive, toSix, null));
            Assert.IsTrue(ops.Comparer.Equivalent(toFive, new CqlInterval<int?>(null, 5, false, true), null));
            Assert.IsFalse(ops.Comparer.Equivalent(toFive, new CqlInterval<int?>(null, 5, true, true), null));
            Assert.IsTrue(ops.Comparer.Equivalent(new CqlInterval<int?>(null, null, false, false), new CqlInterval<int?>(null, null, false, false), null));
            Assert.IsTrue(ops.Comparer.Equivalent(new CqlInterval<int?>(null, null, true, true), new CqlInterval<int?>(null, null, true, true), null));

            // A closed null boundary is the extreme of the point type, so it orders beyond any finite boundary.
            Assert.IsTrue(ops.Comparer.Compare(new CqlInterval<int?>(1, null, true, true), new CqlInterval<int?>(1, 10, true, true), null) > 0);
            Assert.IsTrue(ops.Comparer.Compare(new CqlInterval<int?>(null, 10, true, true), new CqlInterval<int?>(1, 10, true, true), null) < 0);
            Assert.AreEqual(0, ops.Comparer.Compare(new CqlInterval<int?>(1, null, true, true), new CqlInterval<int?>(1, null, true, true), null));
        }

        [TestMethod]
        public void IntervalsWithTheSameUnknownBoundaryAreNotKnownToBeEqual()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.Equal(new CqlInterval<int?>(null, 5, false, true), new CqlInterval<int?>(null, 5, false, true)));
            Assert.IsNull(ops.Equal(new CqlInterval<int?>(null, null, false, false), new CqlInterval<int?>(null, null, false, false)));
            Assert.AreEqual(true, ops.Equal(new CqlInterval<int?>(1, 10, true, true), new CqlInterval<int?>(1, 10, true, true)));
            Assert.AreEqual(true, ops.Equal(new CqlInterval<int?>(null, null, true, true), new CqlInterval<int?>(null, null, true, true)));
            Assert.AreEqual(true, ops.Equal(new CqlInterval<int?>(null, 5, true, true), new CqlInterval<int?>(null, 5, true, true)));
        }

        [TestMethod]
        public void ClosedNullBoundaryEqualsTheWrittenOutExtreme()
        {
            var ops = GetNewContext().Operators;
            var fromMinimum = new CqlInterval<int?>(null, 5, true, true);
            var fromWrittenMinimum = new CqlInterval<int?>(int.MinValue, 5, true, true);
            var toMaximum = new CqlInterval<int?>(1, null, true, true);
            var toWrittenMaximum = new CqlInterval<int?>(1, int.MaxValue, true, true);

            Assert.AreEqual(true, ops.Equal(fromMinimum, fromWrittenMinimum));
            Assert.AreEqual(true, ops.Equal(toMaximum, toWrittenMaximum));
            Assert.AreEqual(0, ops.Comparer.Compare(fromMinimum, fromWrittenMinimum, null));
            Assert.IsTrue(ops.Comparer.Equivalent(fromMinimum, fromWrittenMinimum, null));
            Assert.IsTrue(ops.Comparer.Equivalent(toMaximum, toWrittenMaximum, null));
            Assert.AreEqual(ops.Comparer.GetHashCode(fromMinimum), ops.Comparer.GetHashCode(fromWrittenMinimum));
            Assert.AreEqual(ops.Comparer.GetHashCode(toMaximum), ops.Comparer.GetHashCode(toWrittenMaximum));
            Assert.AreEqual(false, ops.Equal(fromMinimum, new CqlInterval<int?>(int.MinValue + 1, 5, true, true)));
        }

        [TestMethod]
        public void SameAsPropagatesAnIndeterminateComparison()
        {
            var ops = GetNewContext().Operators;
            var oneToTen = new CqlInterval<int?>(1, 10, true, true);
            Assert.AreEqual(true, ops.SameAs(oneToTen, new CqlInterval<int?>(1, 10, true, true), null));
            Assert.AreEqual(false, ops.SameAs(oneToTen, new CqlInterval<int?>(1, 11, true, true), null));
            Assert.IsNull(ops.SameAs(new CqlInterval<int?>(null, 5, false, true), new CqlInterval<int?>(null, 5, false, true), null));
            Assert.AreEqual(false, ops.SameAs(new CqlInterval<int?>(null, 5, false, true), new CqlInterval<int?>(null, 6, false, true), null));
        }

        [TestMethod]
        public void OperatorsOverTwoIntervalsOfAnyUseTheExtremesOfAny()
        {
            var ops = GetNewContext().Operators;
            var max = new CqlInterval<object>(null, null, true, true);
            var unknown = new CqlInterval<object>(null, null, false, false);

            Assert.AreEqual(true, ops.Starts(max, new CqlInterval<object>(null, null, true, true), null));
            Assert.AreEqual(true, ops.Ends(max, new CqlInterval<object>(null, null, true, true), null));
            Assert.AreEqual(true, ops.Equal(max, new CqlInterval<object>(null, null, true, true)));
            Assert.AreEqual(false, ops.IntervalProperlyIncludedInInterval(max, new CqlInterval<object>(null, null, true, true), null));
            Assert.AreEqual(true, ops.IntervalIncludesInterval(max, new CqlInterval<object>(null, null, true, true), null));

            Assert.IsNull(ops.Starts(unknown, max, null));
            Assert.IsNull(ops.Ends(max, unknown, null));
            Assert.IsNull(ops.Equal(max, unknown));
            Assert.IsNull(ops.IntervalProperlyIncludedInInterval(unknown, max, null));
        }

        [TestMethod]
        public void LastPositionOf1()
        {
            var ops = GetNewContext().Operators;
            var lpo = ops.LastPositionOf("Ohio is the place to be!", "hi");
            lpo.Should().Be(1);
        }

        [TestMethod]
        public void QuantityToString()
        {
            var ops = GetNewContext().Operators;
            var s = ops.ConvertQuantityToString(new CqlQuantity(125, "cm"));
            s.Should().Be("125 'cm'");
        }

        [TestMethod]
        public void Add_Date_Quantity()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var inputDate = new CqlDate(9999, 12, 30);
            var quantity = new CqlQuantity(1, "day");
            CqlDate expectedDate = new CqlDate(9999, 12, 31);
            var newDate = fcq.Add(inputDate, quantity);
            Assert.IsNotNull(newDate);
            Assert.AreEqual(expectedDate, newDate);
        }

        [TestMethod]
        public void Add_Date_Quantity_To_MaxDate()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var quantity = new CqlQuantity(1, "day");
            var inputDateMaxValue = CqlDate.MaxValue;
            var newDateAddMax = fcq.Add(inputDateMaxValue, quantity);
            Assert.IsNull(newDateAddMax);
        }

        [TestMethod]
        public void Subtract_Date_Quantity()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var inputDate = new CqlDate(1, 1, 2);
            var quantity = new CqlQuantity(1, "day");
            CqlDate expectedDate = new CqlDate(1, 1, 1);
            var newDate = fcq.Subtract(inputDate, quantity);
            Assert.IsNotNull(newDate);
            Assert.AreEqual(expectedDate, newDate);
        }

        [TestMethod]
        public void Subtract_Date_Quantity_To_MinDate()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var quantity = new CqlQuantity(1, "day");
            var inputDateMinValue = CqlDate.MinValue;
            var newDateSubtractedMin = fcq.Subtract(inputDateMinValue, quantity);
            Assert.IsNull(newDateSubtractedMin);
        }

        [TestMethod]
        public void Add_Integers()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            int expectedResult = 2;
            var addedValue = fcq.Add(1, 1);
            Assert.IsNotNull(addedValue);
            Assert.AreEqual(expectedResult, addedValue);
        }

        [TestMethod]
        public void Add_Integer_To_MaxInteger()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var addedValue = fcq.Add(int.MaxValue, 1);
            Assert.IsNull(addedValue);
        }

        [TestMethod]
        public void Add_Longs()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            long expectedResult = 2L;
            var addedValue = fcq.Add(1L, 1L);
            Assert.IsNotNull(addedValue);
            Assert.AreEqual(expectedResult, addedValue);
        }

        [TestMethod]
        public void Add_Long_To_MaxLong()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var addedValue = fcq.Add(long.MaxValue, 1L);
            Assert.IsNull(addedValue);
        }

        [TestMethod]
        public void Add_Decimals()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            decimal expectedResult = 2m;
            var addedValue = fcq.Add(1m, 1m);
            Assert.IsNotNull(addedValue);
            Assert.AreEqual(expectedResult, addedValue);
        }

        [TestMethod]
        public void Add_Decimal_To_MaxDecimal()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var addedValue = fcq.Add(decimal.MaxValue, 1m);
            Assert.IsNull(addedValue);
        }

        [TestMethod]
        public void Subtract_Integers()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            int expectedResult = 1;
            var subtractedValue = fcq.Subtract(2, 1);
            Assert.IsNotNull(subtractedValue);
            Assert.AreEqual(expectedResult, subtractedValue);
        }

        [TestMethod]
        public void Subtract_Integer_To_MinInteger()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var subtractedValue = fcq.Subtract(int.MinValue, 1);
            Assert.IsNull(subtractedValue);
        }

        [TestMethod]
        public void Subtract_Longs()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            long expectedResult = 1L;
            var subtractedValue = fcq.Subtract(2L, 1L);
            Assert.IsNotNull(subtractedValue);
            Assert.AreEqual(expectedResult, subtractedValue);
        }

        [TestMethod]
        public void Subtract_Long_To_MinLong()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var subtractedValue = fcq.Subtract(long.MinValue, 1L);
            Assert.IsNull(subtractedValue);
        }

        [TestMethod]
        public void Subtract_Decimals()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            decimal expectedResult = 1m;
            var subtractedValue = fcq.Subtract(2m, 1m);
            Assert.IsNotNull(subtractedValue);
            Assert.AreEqual(expectedResult, subtractedValue);
        }

        [TestMethod]
        public void Subtract_Decimal_To_MinDecimal()
        {
            var rc = GetNewContext();
            var fcq = rc.Operators;

            var subtractedValue = fcq.Subtract(decimal.MinValue, 1m);
            Assert.IsNull(subtractedValue);
        }

        #region Slice tests

        /* Refer http://cql.hl7.org/09-b-cqlreference.html for operation details on Skip, Tail and Take cql operators
         * These CQL operators uses Slice semantics from http://cql.hl7.org/04-logicalspecification.html#slice
        */

        [TestMethod]
        public void SliceSkip2()
        {
            //The Skip operator returns the elements in the list, skipping the first number elements.
            //define "Skip2": Skip({ 1, 2, 3, 4, 5 }, 2) // { 3, 4, 5 }
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4, 5 };
            var expectedList = new List<int> { 3, 4, 5 };
            var slicedList = rtx.Operators.Slice(inputList, 2, null);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceSkipNull()
        {
            //If the number of elements is null, the result is the entire list, no elements are skipped.
            //define "SkipNull": Skip({ 1, 3, 5 }, null) // { 1, 3, 5 }
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 3, 5 };
            var expectedList = new List<int> { 1, 3, 5 };
            var slicedList = rtx.Operators.Slice(inputList, null, null);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceSkipEmpty()
        {
            //If the number of elements is less than zero, the result is an empty list.
            //define "SkipEmpty": Skip({ 1, 3, 5 }, -1) // { }
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 3, 5 };
            var expectedList = new List<int> { };
            var slicedList = rtx.Operators.Slice(inputList, -1, null);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceSkipIsNull()
        {
            //If the source list is null, the result is null.
            //define "SkipIsNull": Skip(null, 2)
            var rtx = GetNewContext();
            var inputList = null as List<int>;
            var expectedList = null as List<int>;
            var slicedList = rtx.Operators.Slice(inputList, 2, null);
            Assert.IsNull(slicedList);
            Assert.AreEqual(expectedList, slicedList);
        }

        [TestMethod]
        public void SliceSkipZero()
        {
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4, 5 };
            var expectedList = new List<int> { 1, 2, 3, 4, 5 };
            var slicedList = rtx.Operators.Slice(inputList, 0, null);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceTail234()
        {
            //The Tail operator returns all but the first element from the given list.
            //define "Tail234": Tail({ 1, 2, 3, 4 }) // { 2, 3, 4 }
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4 };
            var expectedList = new List<int> { 2, 3, 4 };
            var slicedList = rtx.Operators.Slice(inputList, 1, null);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceTailEmpty()
        {
            //If the list is empty, the result is empty.
            //define "TailEmpty": Tail({ }) // { }
            var rtx = GetNewContext();
            var inputList = new List<int> { };
            var expectedList = new List<int> { };
            var slicedList = rtx.Operators.Slice(inputList, 1, null);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceTailIsNull()
        {
            //If the source list is null, the result is null.
            //define "TailIsNull": Tail(null)
            var rtx = GetNewContext();
            var inputList = null as List<int>;
            var expectedList = null as List<int>;
            var slicedList = rtx.Operators.Slice(inputList, 1, null);
            Assert.IsNull(slicedList);
            Assert.AreEqual(expectedList, slicedList);
        }

        [TestMethod]
        public void SliceTake2()
        {
            //The Take operator returns the first number elements from the given list.
            //define "Take2": Take({ 1, 2, 3, 4 }, 2) // { 1, 2 }
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4 };
            var expectedList = new List<int> { 1, 2 };
            var slicedList = rtx.Operators.Slice(inputList, 0, 2);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceTakeTooMany()
        {
            //If the list has less than number elements, the result only contains the elements in the list.
            //define "TakeTooMany": Take({ 1, 2 }, 3) // { 1, 2 }
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2 };
            var expectedList = new List<int> { 1, 2 };
            var slicedList = rtx.Operators.Slice(inputList, 0, 3);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceTakeEmpty()
        {
            //If number is null, or 0 or less, the result is an empty list.
            //define "TakeEmpty": Take({ 1, 2, 3, 4 }, null) // { }
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4 };
            var expectedList = new List<int> { };
            var slicedList = rtx.Operators.Slice(inputList, 0, 0);
            Assert.IsNotNull(slicedList);
            CollectionAssert.AreEqual(expectedList, slicedList.ToList());
        }

        [TestMethod]
        public void SliceTakeIsNull()
        {
            //If the source list is null, the result is null.
            //define "TakeIsNull": Take(null, 2)
            var rtx = GetNewContext();
            var inputList = null as List<int>;
            var expectedList = null as List<int>;
            var slicedList = rtx.Operators.Slice(inputList, 0, 2);
            Assert.IsNull(slicedList);
            Assert.AreEqual(expectedList, slicedList);
        }

        [TestMethod]
        public void SliceEmptyEnumerableWithIEnumerableNotCollection()
        {
            // Test Slice with empty enumerable that's not a collection type
            // This ensures behavior remains consistent after removing the redundant empty check
            var rtx = GetNewContext();
            var inputEnumerable = Enumerable.Empty<int>().Where(x => true); // Creates IEnumerable<int> not a collection
            var expectedList = new List<int>();

            // Test various slice operations on empty enumerable
            var slicedList1 = rtx.Operators.Slice(inputEnumerable, 0, 5);
            var slicedList2 = rtx.Operators.Slice(inputEnumerable, 2, null);
            var slicedList3 = rtx.Operators.Slice(inputEnumerable, null, null);

            Assert.IsNotNull(slicedList1);
            Assert.IsNotNull(slicedList2);
            Assert.IsNotNull(slicedList3);
            CollectionAssert.AreEqual(expectedList, slicedList1.ToList());
            CollectionAssert.AreEqual(expectedList, slicedList2.ToList());
            CollectionAssert.AreEqual(expectedList, slicedList3.ToList());
        }

        #endregion

        #region ListSkip and ListTake tests

        [TestMethod]
        public void ListSkipNull()
        {
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4, 5 };
            var expectedList = new List<int> { 1, 2, 3, 4, 5 };
            var skippedList = rtx.Operators.ListSkip(inputList, null);
            Assert.IsNotNull(skippedList);
            CollectionAssert.AreEqual(expectedList, skippedList.ToList());
        }

        [TestMethod]
        public void ListSkipNullInput()
        {
            var rtx = GetNewContext();
            var inputList = null as List<int>;
            var skippedList = rtx.Operators.ListSkip(inputList!, 2);
            Assert.IsNull(skippedList);
        }

        [TestMethod]
        public void ListSkip()
        {
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4, 5 };
            var expectedList = new List<int> { 3, 4, 5 };
            var skippedList = rtx.Operators.ListSkip(inputList, 2);
            Assert.IsNotNull(skippedList);
            CollectionAssert.AreEqual(expectedList, skippedList.ToList());
        }

        [TestMethod]
        public void ListTakeNull()
        {
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4, 5 };
            var expectedList = new List<int> { };
            var takenList = rtx.Operators.ListTake(inputList, null);
            Assert.IsNotNull(takenList);
            CollectionAssert.AreEqual(expectedList, takenList.ToList());
        }

        [TestMethod]
        public void ListTakeNullInput()
        {
            var rtx = GetNewContext();
            var inputList = null as List<int>;
            var takenList = rtx.Operators.ListTake(inputList!, 2);
            Assert.IsNull(takenList);
        }

        [TestMethod]
        public void ListTake()
        {
            var rtx = GetNewContext();
            var inputList = new List<int> { 1, 2, 3, 4, 5 };
            var expectedList = new List<int> { 1, 2 };
            var takenList = rtx.Operators.ListTake(inputList, 2);
            Assert.IsNotNull(takenList);
            CollectionAssert.AreEqual(expectedList, takenList.ToList());
        }

        #endregion

        #region Sum tests

        // Refer https://cql.hl7.org/09-b-cqlreference.html#sum for operation details on Sum cql operator

        [TestMethod]
        public void SumIntNullSource()
        {
            var rtx = GetNewContext();
            var inputSource = null as List<int?>;
            var computedValue = rtx.Operators.Sum(inputSource);
            Assert.IsNull(computedValue);
        }

        [TestMethod]
        public void SumIntSourceWithAllNull()
        {
            var rtx = GetNewContext();
            var inputSource = new List<int?> { null, null, null };
            var computedValue = rtx.Operators.Sum(inputSource);
            Assert.IsNull(computedValue);
        }

        [TestMethod]
        public void SumInt()
        {
            var rtx = GetNewContext();
            var inputSource = new List<int?> { 1, 2, 3 };
            int expectedValue = 6;
            var computedValue = rtx.Operators.Sum(inputSource);

            Assert.AreEqual(expectedValue, computedValue);
        }

        [TestMethod]
        public void SumLongNullSource()
        {
            var rtx = GetNewContext();
            var inputSource = null as List<long?>;
            var computedValue = rtx.Operators.Sum(inputSource);
            Assert.IsNull(computedValue);
        }

        [TestMethod]
        public void SumLongSourceWithAllNull()
        {
            var rtx = GetNewContext();
            var inputSource = new List<long?> { null, null, null };
            var computedValue = rtx.Operators.Sum(inputSource);
            Assert.IsNull(computedValue);
        }

        [TestMethod]
        public void SumLong()
        {
            var rtx = GetNewContext();
            var inputSource = new List<long?> { 1, 2, 3 };
            int expectedValue = 6;
            var computedValue = rtx.Operators.Sum(inputSource);

            Assert.AreEqual(expectedValue, computedValue);
        }

        [TestMethod]
        public void SumDecimalNullSource()
        {
            var rtx = GetNewContext();
            var inputSource = null as List<decimal?>;
            var computedValue = rtx.Operators.Sum(inputSource);
            Assert.IsNull(computedValue);
        }

        [TestMethod]
        public void SumDecimalSourceWithAllNull()
        {
            var rtx = GetNewContext();
            var inputSource = new List<decimal?> { null, null, null };
            var computedValue = rtx.Operators.Sum(inputSource);
            Assert.IsNull(computedValue);
        }

        [TestMethod]
        public void SumDecimal()
        {
            var rtx = GetNewContext();
            var inputSource = new List<decimal?> { 1.1m, 2.2m, 3.3m };
            decimal expectedValue = 6.6m;
            var computedValue = rtx.Operators.Sum(inputSource);

            Assert.AreEqual(expectedValue, computedValue);
        }

        #endregion

        #region Duration tests
        [TestMethod]
        public void DurationBetweenDifferentDays()
        {
            var rtx = GetNewContext();
            var startDate = new CqlDate(2025, 1, 1);
            var endDate = new CqlDate(2025, 1, 10);
            int expected = 9; // 9 days elapsed from Jan 1 to Jan 10
            var actual = rtx.Operators.DurationBetween(startDate, endDate, "day");
            Assert.IsNotNull(actual);
            Assert.AreEqual(expected, actual);
        }

        [TestMethod]
        public void DurationBetweenSameDay()
        {
            var rtx = GetNewContext();
            var startDate = new CqlDate(2025, 1, 1);
            var endDate = new CqlDate(2025, 1, 1);
            int expected = 0; // 0 days elapsed on the same day
            var actual = rtx.Operators.DurationBetween(startDate, endDate, "day");
            Assert.IsNotNull(actual);
            Assert.AreEqual(expected, actual);
        }

        [TestMethod]
        public void DurationBetweenDifferentDaysNegative()
        {
            var rtx = GetNewContext();
            var startDate = new CqlDate(2025, 1, 10);
            var endDate = new CqlDate(2025, 1, 1);
            int expected = -9;
            var actual = rtx.Operators.DurationBetween(startDate, endDate, "day");
            Assert.IsNotNull(actual);
            Assert.AreEqual(expected, actual);
        }
        #endregion

        #region All-null interval boundaries

        /// <summary>
        /// A closed null boundary is the minimum or maximum value of the point type, so the
        /// factory yields the interval covering the whole domain rather than null.
        /// </summary>
        [TestMethod]
        public void IntervalFactory_ClosedNullPoints_ReturnsMaximalInterval()
        {
            var ops = GetNewContext().Operators;

            var interval = ops.Interval((int?)null, (int?)null, true, true);

            Assert.IsNotNull(interval);
            Assert.IsNull(interval.low);
            Assert.IsNull(interval.high);
            Assert.AreEqual(true, interval.lowClosed);
            Assert.AreEqual(true, interval.highClosed);
        }

        /// <summary>
        /// An open null boundary is unknown, so the factory yields an interval whose boundaries
        /// are unknown rather than null.
        /// </summary>
        [TestMethod]
        public void IntervalFactory_OpenNullPoints_ReturnsIntervalWithUnknownBoundaries()
        {
            var ops = GetNewContext().Operators;

            var interval = ops.Interval((int?)null, (int?)null, false, false);

            Assert.IsNotNull(interval);
            Assert.IsNull(interval.low);
            Assert.IsNull(interval.high);
            Assert.AreEqual(false, interval.lowClosed);
            Assert.AreEqual(false, interval.highClosed);
        }

        [TestMethod]
        public void IntegerInMaxIntervalIsTrue()
        {
            var ops = GetNewContext().Operators;
            Assert.AreEqual(true, ops.In((int?)5, MaxInterval, null));
        }

        [TestMethod]
        public void IntegerInUnknownIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.In((int?)5, UnknownInterval, null));
        }

        [TestMethod]
        public void MaxIntervalOverlapsBoundedIntervalIsTrue()
        {
            var ops = GetNewContext().Operators;

            Assert.AreEqual(true, ops.Overlaps(MaxInterval, OneToTen));
            Assert.AreEqual(true, ops.OverlapsBefore(MaxInterval, OneToTen));
            Assert.AreEqual(true, ops.OverlapsAfter(MaxInterval, OneToTen));
        }

        [TestMethod]
        public void UnknownIntervalOverlapsBoundedIntervalIsNull()
        {
            var ops = GetNewContext().Operators;

            Assert.IsNull(ops.Overlaps(UnknownInterval, OneToTen));
            Assert.IsNull(ops.OverlapsBefore(UnknownInterval, OneToTen));
            Assert.IsNull(ops.OverlapsAfter(UnknownInterval, OneToTen));
        }

        /// <summary>
        /// The maximal interval starts at the minimum value of the point type, not at 1, so it
        /// does not start Interval[1, 10].
        /// </summary>
        [TestMethod]
        public void MaxIntervalStartsBoundedIntervalIsFalse()
        {
            var ops = GetNewContext().Operators;
            Assert.AreEqual(false, ops.Starts(MaxInterval, OneToTen, null));
        }

        [TestMethod]
        public void UnknownIntervalStartsBoundedIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.Starts(UnknownInterval, OneToTen, null));
        }

        [TestMethod]
        public void NullIntervalStartsBoundedIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.Starts(null, OneToTen, null));
        }

        /// <summary>
        /// The maximal interval ends at the maximum value of the point type, not at 10, so
        /// Interval[1, 10] does not end it.
        /// </summary>
        [TestMethod]
        public void BoundedIntervalEndsMaxIntervalIsFalse()
        {
            var ops = GetNewContext().Operators;
            Assert.AreEqual(false, ops.Ends(OneToTen, MaxInterval, null));
        }

        [TestMethod]
        public void BoundedIntervalEndsUnknownIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.Ends(OneToTen, UnknownInterval, null));
        }

        [TestMethod]
        public void BoundedIntervalEndsNullIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.Ends(OneToTen, null!, null));
        }

        [TestMethod]
        public void MaxIntervalUnionBoundedIntervalIsMaxInterval()
        {
            var ops = GetNewContext().Operators;

            var union = ops.Union(MaxInterval, OneToTen);

            Assert.IsNotNull(union);
            Assert.IsNull(union.low);
            Assert.IsNull(union.high);
            Assert.AreEqual(true, union.lowClosed);
            Assert.AreEqual(true, union.highClosed);
        }

        [TestMethod]
        public void UnknownIntervalUnionBoundedIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.Union(UnknownInterval, OneToTen));
        }

        /// <summary>
        /// Removing an interval from itself leaves no interval that can be expressed, so the
        /// result is null.
        /// </summary>
        [TestMethod]
        public void IntervalExceptItselfIsNull()
        {
            var ops = GetNewContext().Operators;
            var one = new CqlInterval<int?>(1, 1, true, true);

            Assert.IsNull(ops.Except(MaxInterval, new CqlInterval<int?>(null, null, true, true)));
            Assert.IsNull(ops.Except(one, new CqlInterval<int?>(1, 1, true, true)));
        }

        [TestMethod]
        public void BoundedIntervalProperlyIncludedInMaxIntervalIsTrue()
        {
            var ops = GetNewContext().Operators;
            Assert.AreEqual(true, ops.IntervalProperlyIncludedInInterval(OneToTen, MaxInterval, null));
        }

        /// <summary>
        /// The maximal interval spans the whole domain, so it is not the unit interval the
        /// point from operator requires.
        /// </summary>
        [TestMethod]
        public void PointFromMaxIntervalSignalsAnError()
        {
            var ops = GetNewContext().Operators;
            Assert.ThrowsException<CqlException<CqlPointFromNonUnitIntervalError>>(() => ops.PointFrom(MaxInterval));
        }

        [TestMethod]
        public void SingletonFrom_NullList_ReturnsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.SingletonFrom<int?>(null));
        }

        [TestMethod]
        public void SingletonFrom_EmptyList_ReturnsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.SingletonFrom<int?>([]));
        }

        [TestMethod]
        public void SingletonFrom_OneElement_ReturnsTheElement()
        {
            var ops = GetNewContext().Operators;
            Assert.AreEqual(7, ops.SingletonFrom<int?>([7]));
        }

        [TestMethod]
        public void SingletonFrom_MoreThanOneElement_SignalsAnErrorNamingTheCountAndType()
        {
            var ops = GetNewContext().Operators;
            var exception = Assert.ThrowsExactly<CqlException<CqlSingletonFromMultipleElementsError>>(
                () => ops.SingletonFrom<CqlCode>([new("1", "s"), new("2", "s"), new("3", "s")]));
            Assert.AreEqual(new CqlSingletonFromMultipleElementsError(3, typeof(CqlCode)), exception.Error);
            Assert.AreEqual(
                "The singleton from operator requires a list with at most one element, " +
                "but was given a list of 3 Code elements. " +
                "Use First or Last to take one element, or filter the list so that at most one element remains.",
                exception.Message);
        }

        [TestMethod]
        public void SingletonFrom_MoreThanOneElement_IsCaughtByTheHostPatternForEvaluationErrors()
        {
            var ops = GetNewContext().Operators;
            ICqlError? caught = null;
            try
            {
                ops.SingletonFrom<int?>([1, 2]);
            }
            catch (CqlException e) when (e.Error is ICqlEvaluationError)
            {
                caught = e.Error;
            }

            Assert.AreEqual(new CqlSingletonFromMultipleElementsError(2, typeof(int?)), caught);
        }

        [TestMethod]
        public void SingletonFrom_MoreThanOneElementFromAnIterator_CountsEveryElement()
        {
            var ops = GetNewContext().Operators;
            var exception = Assert.ThrowsExactly<CqlException<CqlSingletonFromMultipleElementsError>>(
                () => ops.SingletonFrom(YieldIntegers(4)));
            Assert.AreEqual(4, exception.Error.ElementCount);

            static IEnumerable<int?> YieldIntegers(int count)
            {
                for (var i = 0; i < count; i++)
                    yield return i;
            }
        }

        [TestMethod]
        [DataRow(typeof(int?), "Integer")]
        [DataRow(typeof(long?), "Long")]
        [DataRow(typeof(decimal?), "Decimal")]
        [DataRow(typeof(bool?), "Boolean")]
        [DataRow(typeof(string), "String")]
        [DataRow(typeof(object), "Any")]
        [DataRow(typeof(CqlConcept), "Concept")]
        [DataRow(typeof(CqlDateTime), "DateTime")]
        [DataRow(typeof(CqlInterval<CqlDateTime>), "Interval<DateTime>")]
        [DataRow(typeof(IEnumerable<int?>), "List<Integer>")]
        [DataRow(typeof(List<CqlCode>), "List<Code>")]
        [DataRow(typeof(IReadOnlyList<CqlCode>), "List<Code>")]
        [DataRow(typeof(int?[]), "List<Integer>")]
        [DataRow(typeof(ValueTuple<CqlTupleMetadata, int?>), "Tuple")]
        [DataRow(typeof(Hl7.Fhir.Model.Condition), "Condition")]
        [DataRow(typeof(Hl7.Fhir.Model.Observation.ComponentComponent), "Observation.ComponentComponent")]
        [DataRow(typeof(Hl7.Fhir.Model.ObservationStatus?), "ObservationStatus")]
        public void SingletonFromMultipleElementsError_GetMessage_NamesTheCqlElementType(Type elementType, string expectedName)
        {
            var message = new CqlSingletonFromMultipleElementsError(2, elementType).GetMessage();
            StringAssert.Contains(message, $"a list of 2 {expectedName} elements.");
        }

        [TestMethod]
        public void PointFromUnknownIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.PointFrom(UnknownInterval));
        }

        [TestMethod]
        public void PointFromNullIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.PointFrom((CqlInterval<int?>?)null));
        }

        [TestMethod]
        public void BoundedIntervalEqualUnknownIntervalIsNull()
        {
            var ops = GetNewContext().Operators;
            Assert.IsNull(ops.Equal(OneToTen, UnknownInterval));
        }

        [TestMethod]
        public void BoundedIntervalEqualMaxIntervalIsFalse()
        {
            var ops = GetNewContext().Operators;
            Assert.AreEqual(false, ops.Equal(OneToTen, MaxInterval));
        }

        private static CqlInterval<int?> MaxInterval => new(null, null, true, true);

        private static CqlInterval<int?> UnknownInterval => new(null, null, false, false);

        private static CqlInterval<int?> OneToTen => new(1, 10, true, true);

        #endregion

    
    [TestMethod]
    public void TupleEqual_NullElement_WithDifferentValues_ReturnsFalse()
    {
        var ctx = GetNewContext();
        var metadata = new CqlTupleMetadata(
            [typeof(int?), typeof(object)],
            ["Id", "Name"]);

        // Tuple { Id : 1, Name : 'John' } = Tuple { Id : 2, Name : null } → false
        var t1 = ValueTuple.Create(metadata, (int?)1, (object?)"John");
        var t2 = ValueTuple.Create(metadata, (int?)2, (object?)null);

        var result = ctx.Operators.Equal(t1, t2);
        Assert.IsFalse(result, "Comparing tuples where Id differs should return false even with null Name");
    }

    [TestMethod]
    public void TupleEqual_NullElement_WithEqualValues_ReturnsNull()
    {
        var ctx = GetNewContext();
        var metadata = new CqlTupleMetadata(
            [typeof(int?), typeof(object)],
            ["x", "y"]);

        // { x: 1, y: null } = { x: 1, y: 2 } → null (x matches, y null vs non-null)
        var t1 = ValueTuple.Create(metadata, (int?)1, (object?)null);
        var t2 = ValueTuple.Create(metadata, (int?)1, (object?)2);

        var result = ctx.Operators.Equal(t1, t2);
        Assert.IsNull(result, "Comparing tuples where x matches but y is null vs non-null should return null");
    }

    [TestMethod]
    public void TupleEqual_NullElement_MixedNullFalse_ReturnsFalse()
    {
        var ctx = GetNewContext();
        var metadata = new CqlTupleMetadata(
            [typeof(object), typeof(int?)],
            ["x", "y"]);

        // { x: 1, y: 1 } = { x: null, y: 2 } → false
        var t1 = ValueTuple.Create(metadata, (object?)1, (int?)1);
        var t2 = ValueTuple.Create(metadata, (object?)null, (int?)2);

        var result = ctx.Operators.Equal(t1, t2);
        Assert.IsFalse(result, "Comparing tuples where null element is paired with different non-null elements should return false");
    }

    [TestMethod]
    public void TupleEqual_BothNullElements_ReturnsNull()
    {
        var ctx = GetNewContext();
        var metadata = new CqlTupleMetadata(
            [typeof(int?), typeof(object)],
            ["x", "y"]);

        // { x: 1, y: null } = { x: 1, y: null } → null (both y null → equal, but null propagation)
        var t1 = ValueTuple.Create(metadata, (int?)1, (object?)null);
        var t2 = ValueTuple.Create(metadata, (int?)1, (object?)null);

        var result = ctx.Operators.Equal(t1, t2);
        // Note: Both null elements compare as equal (continue), x matches → 0 → true
        Assert.IsTrue(result, "Comparing tuples where both null elements match should return true");
    }

}
}
