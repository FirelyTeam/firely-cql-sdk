/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;

namespace CoreTests
{
    /// <summary>
    /// Interval intersect over boundaries that cannot be compared: quantities of different dimensions, and dates of
    /// different precision that agree as far as both go. CQL 1.5.3 Errata 2, Appendix B - CQL Reference, section
    /// "Intersect": "the operator returns the interval that defines the overlapping portion of both arguments. If
    /// the arguments do not overlap, this operator returns null." Whether such intervals overlap is unknown, so
    /// the result is null, and a boundary that cannot be decided is unknown (null open). Neither depends on the
    /// order of the arguments.
    /// </summary>
    [TestClass]
    [TestCategory("UnitTest")]
    public class IntervalIntersectIncomparableBoundaryTests
    {
        private static readonly CqlContext Context = FhirCqlContext.WithDataSource();

        private static CqlInterval<CqlQuantity?> Quantities(decimal low, decimal high, string unit) =>
            new(new CqlQuantity(low, unit), new CqlQuantity(high, unit), true, true);

        private static CqlInterval<CqlDate?> Dates(CqlDate low, CqlDate high) =>
            new(low, high, true, true);

        [TestMethod]
        [DataRow("mg", "s")]
        [DataRow("mm[Hg]", "g")]
        public void QuantitiesOfDifferentDimensions_IntersectToNullInEitherOrder(string leftUnit, string rightUnit)
        {
            var left = Quantities(1m, 3m, leftUnit);
            var right = Quantities(2m, 5m, rightUnit);

            Assert.IsNull(Context.Operators.Intersect(left, right));
            Assert.IsNull(Context.Operators.Intersect(right, left));
        }

        [TestMethod]
        public void QuantitiesOfOneDimension_IntersectAcrossUnits()
        {
            var left = Quantities(1m, 3m, "g");
            var right = Quantities(2000m, 5000m, "mg");

            foreach (var result in new[] { Context.Operators.Intersect(left, right), Context.Operators.Intersect(right, left) })
            {
                Assert.IsNotNull(result);
                Assert.AreEqual(true, Context.Operators.Equal(new CqlQuantity(2m, "g"), result.low));
                Assert.AreEqual(true, Context.Operators.Equal(new CqlQuantity(3m, "g"), result.high));
            }
        }

        [TestMethod]
        public void DatesWhoseOverlapIsUnknown_IntersectToNullInEitherOrder()
        {
            // Whether 2012-06-01 is at or after the start "2012" of the other interval is known, but whether the
            // year 2012 ends at or after 2012-03 is not.
            var left = Dates(new CqlDate(2012, 3, null), new CqlDate(2012, 6, 1));
            var right = Dates(new CqlDate(2011, null, null), new CqlDate(2012, null, null));

            Assert.IsNull(Context.Operators.Intersect(left, right));
            Assert.IsNull(Context.Operators.Intersect(right, left));
        }

        [TestMethod]
        public void DatesWithOneUndecidedBoundary_IntersectToAnUnknownBoundaryInEitherOrder()
        {
            // The intervals overlap whatever day and month "2012" stands for. Which of the two starts later is
            // unknown; the earlier end is 2013-06-01.
            var left = Dates(new CqlDate(2012, 1, 1), new CqlDate(2014, 1, 1));
            var right = Dates(new CqlDate(2012, null, null), new CqlDate(2013, 6, 1));

            foreach (var result in new[] { Context.Operators.Intersect(left, right), Context.Operators.Intersect(right, left) })
            {
                Assert.IsNotNull(result);
                Assert.IsNull(result.low);
                Assert.AreEqual(false, result.lowClosed);
                Assert.AreEqual(new CqlDate(2013, 6, 1), result.high);
                Assert.AreEqual(true, result.highClosed);
            }
        }

        [TestMethod]
        public void DatesWithAnUndecidedHighBoundary_IntersectToAnUnknownBoundaryInEitherOrder()
        {
            var left = Dates(new CqlDate(2010, 1, 1), new CqlDate(2012, 6, 1));
            var right = Dates(new CqlDate(2011, 3, 1), new CqlDate(2012, null, null));

            foreach (var result in new[] { Context.Operators.Intersect(left, right), Context.Operators.Intersect(right, left) })
            {
                Assert.IsNotNull(result);
                Assert.AreEqual(new CqlDate(2011, 3, 1), result.low);
                Assert.AreEqual(true, result.lowClosed);
                Assert.IsNull(result.high);
                Assert.AreEqual(false, result.highClosed);
            }
        }

        [TestMethod]
        public void DateTimesOfDifferentPrecisionThatDiffer_IntersectToKnownBoundaries()
        {
            var left = DateTimes("2024-01-01T00:00:00Z", "2024-01-05T00:00:00Z");
            var right = DateTimes("2023-12-31T23:59:59.999Z", "2024-12-31T23:59:59.999Z");

            foreach (var result in new[] { Context.Operators.Intersect(left, right), Context.Operators.Intersect(right, left) })
            {
                Assert.IsNotNull(result);
                Assert.AreSame(left.low, result.low);
                Assert.AreEqual(true, result.lowClosed);
                Assert.AreSame(left.high, result.high);
                Assert.AreEqual(true, result.highClosed);
            }
        }

        private static CqlInterval<CqlDateTime?> DateTimes(string low, string high)
        {
            Assert.IsTrue(CqlDateTime.TryParse(low, out var lowValue));
            Assert.IsTrue(CqlDateTime.TryParse(high, out var highValue));
            return new(lowValue, highValue, true, true);
        }
    }
}
