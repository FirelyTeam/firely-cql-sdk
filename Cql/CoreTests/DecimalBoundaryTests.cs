/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Fhir;
using Hl7.Cql.Runtime;

namespace CoreTests
{
    /// <summary>
    /// "The HighBoundary function returns the greatest possible value of the input to the specified precision" and
    /// LowBoundary "the least possible value" (CQL Reference, sections "HighBoundary" and "LowBoundary"). A Decimal
    /// stands for every value within half a unit of its last decimal, so <c>1.587</c> is from <c>1.5865</c> to
    /// <c>1.5875</c>; the CQL 2.0 Reference gives <c>LowBoundary(1.587, 8) // 1.58650000</c>,
    /// <c>HighBoundary(1.587) // 1.58750000</c>, <c>HighBoundary(1.587, 2) // 1.59</c> and
    /// <c>HighBoundary(1.587, 0) // 2</c>. A Decimal has "a scale (meaning number of possible digits to the right of
    /// the decimal) of 8" (section "Decimal"), and "If the precision is greater than the maximum possible precision
    /// of the implementation, the result is null."
    /// </summary>
    [TestClass]
    [TestCategory("UnitTest")]
    public class DecimalBoundaryTests
    {
        private static readonly CqlContext Context = FhirCqlContext.WithDataSource();

        private static string? Text(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);

        [TestMethod]
        [DataRow("1.587", "1.58750000", "1.58650000", DisplayName = "the specification's example")]
        [DataRow("1.58888", "1.58888500", "1.58887500", DisplayName = "conformance cases HighBoundaryNullPrecision and LowBoundaryNullPrecision")]
        [DataRow("1", "1.50000000", "0.50000000", DisplayName = "a whole number is within a half of itself")]
        [DataRow("1.0", "1.05000000", "0.95000000", DisplayName = "a decimal written with a zero decimal keeps it")]
        [DataRow("0", "0.50000000", "-0.50000000", DisplayName = "zero")]
        [DataRow("1.5879999", "1.58799995", "1.58799985", DisplayName = "an input with one decimal less than the greatest precision")]
        [DataRow("1.58799999", "1.58800000", "1.58799998", DisplayName = "an input with every decimal: the half step carries to the next value")]
        [DataRow("-1.587", "-1.58650000", "-1.58750000", DisplayName = "a negative value")]
        [DataRow("-1", "-0.50000000", "-1.50000000", DisplayName = "a negative whole number")]
        [DataRow("-0.5", "-0.45000000", "-0.55000000", DisplayName = "a negative fraction")]
        public void Boundary_NullPrecision_IsHalfAStepEitherSide(string input, string high, string low)
        {
            var value = decimal.Parse(input, CultureInfo.InvariantCulture);
            Assert.AreEqual(high, Text(Context.Operators.HighBoundary(value, null)), "HighBoundary");
            Assert.AreEqual(low, Text(Context.Operators.LowBoundary(value, null)), "LowBoundary");
            // The greatest precision is 8, so an explicit 8 is the same answer.
            Assert.AreEqual(high, Text(Context.Operators.HighBoundary(value, 8)), "HighBoundary at 8");
            Assert.AreEqual(low, Text(Context.Operators.LowBoundary(value, 8)), "LowBoundary at 8");
        }

        [TestMethod]
        public void Boundary_PrecisionThatHoldsTheHalfStep_WritesItOutToThatPrecision()
        {
            Assert.AreEqual("1.587500", Text(Context.Operators.HighBoundary(1.587m, 6)));
            Assert.AreEqual("1.586500", Text(Context.Operators.LowBoundary(1.587m, 6)));
            Assert.AreEqual("-1.586500", Text(Context.Operators.HighBoundary(-1.587m, 6)));
            Assert.AreEqual("-1.587500", Text(Context.Operators.LowBoundary(-1.587m, 6)));
            // One decimal more than the input has is exactly the half step.
            Assert.AreEqual("1.5875", Text(Context.Operators.HighBoundary(1.587m, 4)));
            Assert.AreEqual("1.5865", Text(Context.Operators.LowBoundary(1.587m, 4)));
        }

        [TestMethod]
        public void Boundary_PrecisionCoarserThanTheHalfStep_RoundsTheLowDownAndTheHighUp()
        {
            Assert.AreEqual("1.59", Text(Context.Operators.HighBoundary(1.587m, 2)));
            Assert.AreEqual("1.58", Text(Context.Operators.LowBoundary(1.587m, 2)));
            Assert.AreEqual("2", Text(Context.Operators.HighBoundary(1.587m, 0)));
            Assert.AreEqual("1", Text(Context.Operators.LowBoundary(1.587m, 0)));
            Assert.AreEqual("-1.58", Text(Context.Operators.HighBoundary(-1.587m, 2)));
            Assert.AreEqual("-1.59", Text(Context.Operators.LowBoundary(-1.587m, 2)));
            Assert.AreEqual("-1", Text(Context.Operators.HighBoundary(-1.587m, 0)));
            Assert.AreEqual("-2", Text(Context.Operators.LowBoundary(-1.587m, 0)));
        }

        [TestMethod]
        public void Boundary_AtThePrecisionOfTheInput_IsTheNextValueAtThatPrecision()
        {
            // 1.587 is from 1.5865 to 1.5875: rounded down and up at three decimals.
            Assert.AreEqual("1.588", Text(Context.Operators.HighBoundary(1.587m, 3)));
            Assert.AreEqual("1.586", Text(Context.Operators.LowBoundary(1.587m, 3)));
            Assert.AreEqual("2", Text(Context.Operators.HighBoundary(1m, 0)));
            Assert.AreEqual("0", Text(Context.Operators.LowBoundary(1m, 0)));
            // 1.50 is from 1.495 to 1.505, and so is not a whole number's boundary at one decimal.
            Assert.AreEqual("1.6", Text(Context.Operators.HighBoundary(1.50m, 1)));
            Assert.AreEqual("1.4", Text(Context.Operators.LowBoundary(1.50m, 1)));
            Assert.AreEqual("2", Text(Context.Operators.HighBoundary(1.50m, 0)));
            Assert.AreEqual("1", Text(Context.Operators.LowBoundary(1.50m, 0)));
        }

        [TestMethod]
        public void Boundary_PrecisionBeyondTheGreatest_IsNull()
        {
            Assert.IsNull(Context.Operators.HighBoundary(1.587m, 9));
            Assert.IsNull(Context.Operators.LowBoundary(1.587m, 9));
            Assert.IsNull(Context.Operators.HighBoundary(1.587m, 28));
            Assert.IsNull(Context.Operators.LowBoundary(1.587m, 256));
            Assert.IsNull(Context.Operators.HighBoundary(1.587m, -1));
        }

        [TestMethod]
        public void Boundary_AtTheEdgeOfTheDecimalRange_IsNullWhenItCannotBeRepresented()
        {
            // The greatest CQL Decimal, (10^28 - 1) / 10^8, has every decimal: its least value is one step below.
            Assert.AreEqual("99999999999999999999.99999998", Text(Context.Operators.LowBoundary(99999999999999999999.99999999m, null)));
            Assert.AreEqual("99999999999999999999.50000000", Text(Context.Operators.HighBoundary(99999999999999999999m, null)));
            Assert.AreEqual("-99999999999999999999.50000000", Text(Context.Operators.LowBoundary(-99999999999999999999m, null)));
            // A .NET decimal beyond the CQL range has more digits than a boundary with 8 decimals can hold: the
            // addition would round instead, or overflow. Either way the answer is null, not a rounded value and
            // not an exception.
            Assert.IsNull(Context.Operators.HighBoundary(1000000000000000000000m, null));
            Assert.IsNull(Context.Operators.LowBoundary(1000000000000000000000m, null));
            Assert.IsNull(Context.Operators.HighBoundary(-1000000000000000000000m, null));
            Assert.IsNull(Context.Operators.HighBoundary(decimal.MaxValue, null));
            Assert.IsNull(Context.Operators.LowBoundary(decimal.MaxValue, null));
            Assert.IsNull(Context.Operators.HighBoundary(decimal.MinValue, null));
            Assert.IsNull(Context.Operators.LowBoundary(decimal.MinValue, null));
            // With no decimals requested the boundary of such a value is the next whole number, where there is one.
            Assert.AreEqual(1000000000000000000001m, Context.Operators.HighBoundary(1000000000000000000000m, 0));
            Assert.AreEqual(decimal.MaxValue - 1, Context.Operators.LowBoundary(decimal.MaxValue, 0));
            Assert.AreEqual(decimal.MinValue + 1, Context.Operators.HighBoundary(decimal.MinValue, 0));
            Assert.IsNull(Context.Operators.HighBoundary(decimal.MaxValue, 0));
            Assert.IsNull(Context.Operators.LowBoundary(decimal.MinValue, 0));
        }

        [TestMethod]
        public void Boundary_NullInput_IsNull()
        {
            Assert.IsNull(Context.Operators.HighBoundary((decimal?)null, 8));
            Assert.IsNull(Context.Operators.LowBoundary((decimal?)null, null));
        }
    }
}
