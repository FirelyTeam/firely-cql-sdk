/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// The semantics of an uncertainty, CQL 1.5.3 Errata 2, Language Semantics, "Uncertainty": the comparison and
/// arithmetic operators and the implicit conversion from a point value. The rows named after the specification are
/// its own examples.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class CqlUncertainTests
{
    private static CqlUncertain<int> Uncertainty(int low, int high) => new(low, high);

    [TestMethod]
    [DataRow(1, 10, 1, 10, null, DisplayName = "specification: uncertainty[1, 10] = uncertainty[1, 10]")]
    [DataRow(1, 10, 21, 30, false, DisplayName = "specification: uncertainty[1, 10] = uncertainty[21, 30]")]
    [DataRow(2, 2, 2, 2, true, DisplayName = "specification: uncertainty[2, 2] = uncertainty[2, 2]")]
    [DataRow(2, 2, 3, 3, false, DisplayName = "two different point values")]
    [DataRow(1, 10, 10, 20, null, DisplayName = "ranges that share one end")]
    [DataRow(5, 5, 1, 10, null, DisplayName = "a point value inside a range")]
    [DataRow(11, 11, 1, 10, false, DisplayName = "a point value outside a range")]
    public void Equal(int lowA, int highA, int lowB, int highB, bool? expected)
    {
        Assert.AreEqual(expected, CqlUncertain<int>.Equal(Uncertainty(lowA, highA), Uncertainty(lowB, highB)));
        Assert.AreEqual(expected, CqlUncertain<int>.Equal(Uncertainty(lowB, highB), Uncertainty(lowA, highA)));
    }

    [TestMethod]
    [DataRow(30, 40, 50, 60, true, DisplayName = "specification: uncertainty[30, 40] < uncertainty[50, 60]")]
    [DataRow(30, 40, 35, 45, null, DisplayName = "specification: uncertainty[30, 40] < uncertainty[35, 45]")]
    [DataRow(30, 40, 20, 30, false, DisplayName = "specification: uncertainty[30, 40] < uncertainty[20, 30]")]
    [DataRow(30, 40, 40, 50, null, DisplayName = "ranges that share one end")]
    [DataRow(1, 1, 2, 2, true, DisplayName = "two point values, less")]
    [DataRow(2, 2, 2, 2, false, DisplayName = "two point values, equal")]
    public void Less(int lowA, int highA, int lowB, int highB, bool? expected)
    {
        Assert.AreEqual(expected, CqlUncertain<int>.Less(Uncertainty(lowA, highA), Uncertainty(lowB, highB)));
        Assert.AreEqual(expected, CqlUncertain<int>.Greater(Uncertainty(lowB, highB), Uncertainty(lowA, highA)));
    }

    [TestMethod]
    [DataRow(30, 40, 40, 50, true, DisplayName = "specification: uncertainty[30, 40] <= uncertainty[40, 50]")]
    [DataRow(30, 40, 35, 45, null, DisplayName = "overlapping ranges")]
    [DataRow(30, 40, 20, 29, false, DisplayName = "a range wholly above the other")]
    [DataRow(30, 40, 20, 30, null, DisplayName = "ranges that share the low end of the first")]
    [DataRow(2, 2, 2, 2, true, DisplayName = "two point values, equal")]
    [DataRow(3, 3, 2, 2, false, DisplayName = "two point values, greater")]
    public void LessOrEqual(int lowA, int highA, int lowB, int highB, bool? expected)
    {
        Assert.AreEqual(expected, CqlUncertain<int>.LessOrEqual(Uncertainty(lowA, highA), Uncertainty(lowB, highB)));
        Assert.AreEqual(expected, CqlUncertain<int>.GreaterOrEqual(Uncertainty(lowB, highB), Uncertainty(lowA, highA)));
    }

    [TestMethod]
    public void LessOrEqual_IsNotEqualOrLess()
    {
        // "A = B or A < B is not equivalent to A <= B because of the uncertainty."
        var a = Uncertainty(30, 40);
        var b = Uncertainty(40, 50);

        Assert.AreEqual(true, CqlUncertain<int>.LessOrEqual(a, b));
        Assert.IsNull(CqlUncertain<int>.Equal(a, b));
        Assert.IsNull(CqlUncertain<int>.Less(a, b));
    }

    [TestMethod]
    public void Greater_ComparesWithAPointValue()
    {
        // "uncertainty[17, 44] > 2": the point value converts to an uncertainty of width zero.
        Assert.AreEqual(true, CqlUncertain<int>.Greater(Uncertainty(17, 44), 2));
        Assert.IsNull(CqlUncertain<int>.Greater(Uncertainty(17, 44), 20));
        Assert.AreEqual(false, CqlUncertain<int>.Greater(Uncertainty(17, 44), 44));
    }

    [TestMethod]
    public void Arithmetic()
    {
        // "uncertainty[17, 44] + uncertainty[5, 10] // returns uncertainty[22, 54]" and
        // "uncertainty[17, 44] * uncertainty[2, 4] // returns uncertainty[34, 176]".
        Assert.AreEqual(Uncertainty(22, 54), CqlUncertain<int>.Add(Uncertainty(17, 44), Uncertainty(5, 10)));
        Assert.AreEqual(Uncertainty(34, 176), CqlUncertain<int>.Multiply(Uncertainty(17, 44), Uncertainty(2, 4)));
        Assert.AreEqual(Uncertainty(7, 39), CqlUncertain<int>.Subtract(Uncertainty(17, 44), Uncertainty(5, 10)));
        Assert.AreEqual(Uncertainty(-44, -17), CqlUncertain<int>.Negate(Uncertainty(17, 44)));
    }

    [TestMethod]
    [DataRow(-3, 2, 4, 5, -15, 10, DisplayName = "a range across zero")]
    [DataRow(-3, -2, 4, 5, -15, -8, DisplayName = "a negative range")]
    [DataRow(-3, 2, -5, 4, -12, 15, DisplayName = "two ranges across zero")]
    [DataRow(0, 0, -5, 4, 0, 0, DisplayName = "zero")]
    public void Multiply_TakesTheLeastAndTheGreatestProduct(int lowA, int highA, int lowB, int highB, int expectedLow, int expectedHigh) =>
        Assert.AreEqual(Uncertainty(expectedLow, expectedHigh), CqlUncertain<int>.Multiply(Uncertainty(lowA, highA), Uncertainty(lowB, highB)));

    [TestMethod]
    public void Arithmetic_OutsideTheRangeOfThePointType_IsNull()
    {
        Assert.IsNull(CqlUncertain<int>.Add(Uncertainty(1, int.MaxValue), Uncertainty(1, 1)));
        Assert.IsNull(CqlUncertain<int>.Subtract(Uncertainty(int.MinValue, 0), Uncertainty(1, 1)));
        Assert.IsNull(CqlUncertain<int>.Multiply(Uncertainty(1, int.MaxValue), Uncertainty(2, 2)));
        Assert.IsNull(CqlUncertain<int>.Negate(Uncertainty(int.MinValue, 0)));
    }

    [TestMethod]
    public void WidthZero_IsThePointValue()
    {
        CqlUncertain<int> point = 7;

        Assert.IsTrue(point.IsCertain);
        Assert.AreEqual(7, point.CertainValue);
        Assert.AreEqual(Uncertainty(7, 7), point);
        Assert.AreEqual("7", point.ToString());
    }

    [TestMethod]
    public void WiderThanZero_HasNoCertainValue()
    {
        var wide = Uncertainty(16, 44);

        Assert.IsFalse(wide.IsCertain);
        Assert.IsNull(wide.CertainValue);
        Assert.AreEqual("uncertainty[16, 44]", wide.ToString());
    }

    [TestMethod]
    public void LowAboveHigh_IsRejected() =>
        Assert.ThrowsExactly<ArgumentException>(() => Uncertainty(2, 1));

    [TestMethod]
    public void OtherPointTypes()
    {
        Assert.AreEqual(true, CqlUncertain<long>.Less(new(1L, 2L), new(3L, 4L)));
        Assert.AreEqual(new CqlUncertain<decimal>(1.5m, 3.0m), CqlUncertain<decimal>.Add(new(1.0m, 2.0m), new(0.5m, 1.0m)));
    }

    [TestMethod]
    public void Comparisons_AgreeWithEveryPairOfValues()
    {
        var ranges = (from low in Enumerable.Range(-2, 5) from high in Enumerable.Range(low, 3 - low) select Uncertainty(low, high)).ToList();

        foreach (var a in ranges)
            foreach (var b in ranges)
            {
                Assert.AreEqual(decided(a, b, (x, y) => x == y), CqlUncertain<int>.Equal(a, b), $"{a} = {b}");
                Assert.AreEqual(decided(a, b, (x, y) => x < y), CqlUncertain<int>.Less(a, b), $"{a} < {b}");
                Assert.AreEqual(decided(a, b, (x, y) => x <= y), CqlUncertain<int>.LessOrEqual(a, b), $"{a} <= {b}");
                Assert.AreEqual(decided(a, b, (x, y) => x > y), CqlUncertain<int>.Greater(a, b), $"{a} > {b}");
                Assert.AreEqual(decided(a, b, (x, y) => x >= y), CqlUncertain<int>.GreaterOrEqual(a, b), $"{a} >= {b}");
            }

        static bool? decided(CqlUncertain<int> a, CqlUncertain<int> b, Func<int, int, bool> holds)
        {
            var answers = (from x in values(a) from y in values(b) select holds(x, y)).Distinct().ToList();
            return answers.Count == 1 ? answers[0] : null;
        }

        static IEnumerable<int> values(CqlUncertain<int> range) => Enumerable.Range(range.Low, range.High - range.Low + 1);
    }

    [TestMethod]
    public void ToString_DoesNotDependOnTheCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
            Assert.AreEqual("uncertainty[1.5, 2.5]", new CqlUncertain<decimal>(1.5m, 2.5m).ToString());
            Assert.AreEqual("1.5", new CqlUncertain<decimal>(1.5m, 1.5m).ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
