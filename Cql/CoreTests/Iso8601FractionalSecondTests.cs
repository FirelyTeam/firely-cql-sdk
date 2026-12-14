/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Iso8601;

namespace CoreTests;

/// <summary>
/// The fractional second of an ISO 8601 date time or time may have any number of digits. It is a fraction of a
/// second, so fewer than three digits are padded to milliseconds, and digits past the millisecond are truncated: CQL
/// 1.5.3 §5, Timing Calculations, has systems with more than millisecond precision quantize to the millisecond.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class Iso8601FractionalSecondTests
{
    [TestMethod]
    [DataRow("2017-12-21T02:00:00.1", 100)]
    [DataRow("2017-12-21T02:00:00.12", 120)]
    [DataRow("2017-12-21T02:00:00.123", 123)]
    [DataRow("2017-12-21T02:00:00.1234", 123)]
    [DataRow("2017-12-21T02:00:00.1239", 123)]
    [DataRow("2017-12-21T02:00:00.999999", 999)]
    [DataRow("2017-12-21T02:00:00.000001", 0)]
    [DataRow("2017-12-21T02:00:00.123456789Z", 123)]
    [DataRow("2017-12-21T02:00:00.123456+05:30", 123)]
    public void DateTimeIso8601_FractionalSecond_IsMilliseconds(string text, int expected)
    {
        Assert.IsTrue(DateTimeIso8601.TryParse(text, out var value));

        Assert.AreEqual(expected, value!.Millisecond);
        Assert.AreEqual(0, value.Second);
        Assert.AreEqual(DateTimePrecision.Millisecond, value.Precision);
    }

    [TestMethod]
    public void DateTimeIso8601_FractionalSecond_KeepsTheOffset()
    {
        Assert.IsTrue(DateTimeIso8601.TryParse("2017-12-21T02:00:00.123456+05:30", out var value));

        Assert.AreEqual(5, value!.OffsetHour);
        Assert.AreEqual(new TimeSpan(5, 30, 0), value.DateTimeOffset.Offset);
    }

    [TestMethod]
    [DataRow("23:59:59.1", 100)]
    [DataRow("23:59:59.12", 120)]
    [DataRow("23:59:59.123", 123)]
    [DataRow("23:59:59.1234", 123)]
    [DataRow("23:59:59.9999", 999)]
    [DataRow("T23:59:59.1234", 123)]
    public void TimeIso8601_FractionalSecond_IsMilliseconds(string text, int expected)
    {
        Assert.IsTrue(TimeIso8601.TryParse(text, out var value));

        Assert.AreEqual(expected, value!.Millisecond);
        Assert.AreEqual(59, value.Second);
        Assert.AreEqual(DateTimePrecision.Millisecond, value.Precision);
    }

    [TestMethod]
    [DataRow("23:59:59.10000")]
    [DataRow("23:59:59.12345")]
    public void TimeIso8601_FractionalSecondDigits_AreNotReadAsAnOffset(string text)
    {
        Assert.IsTrue(TimeIso8601.TryParse(text, out var value));

        Assert.IsNull(value!.OffsetHour);
        Assert.AreEqual(text[..12], value.ToString());
    }

    [TestMethod]
    [DataRow("2017-12-21T02:00:00.")]
    [DataRow("2017-12-21T02:00.123")]
    [DataRow("2017-12-21T02:00:00.12a")]
    public void DateTimeIso8601_MalformedFractionalSecond_DoesNotParse(string text) =>
        Assert.IsFalse(DateTimeIso8601.TryParse(text, out _));
}
