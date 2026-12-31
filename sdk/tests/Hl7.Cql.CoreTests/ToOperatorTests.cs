/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Operators;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// Spec §9.B, Type Operators: the String overloads of ToDate, ToDateTime, ToDecimal, ToInteger, ToLong, ToQuantity
/// and ToTime, the number overloads of ToBoolean and ToInteger, and ToString of a DateTime. Each conversion gives the
/// value the specification describes for an argument in its format, and null, never an exception, for any other
/// argument.
/// </summary>
/// <remarks>
/// Each table holds the forms a conversion accepts, followed by the forms it rejects.
/// </remarks>
[TestClass]
[TestCategory("UnitTest")]
public class ToOperatorTests
{
    private static ICqlOperators Operators() => FhirCqlContext.WithDataSource().Operators;

    #region ToBoolean

    /// <summary>
    /// "If the input is an Integer or Long, the result is true if the integer is 1, false if the integer is 0. If the
    /// input is a Decimal, the result is true if the decimal is 1.0, false if the decimal is 0.0." Any other number
    /// "cannot be interpreted as a valid Boolean value", so the result is null.
    /// </summary>
    private static IEnumerable<object?[]> ToBooleanOfANumberCases =>
    [
        ["Integer 1", 1, true],
        ["Integer 0", 0, false],
        ["Long 1", 1L, true],
        ["Long 0", 0L, false],
        ["Decimal 1.0", 1.0m, true],
        ["Decimal 0.0", 0.0m, false],
        ["Integer 2", 2, null],
        ["Integer -1", -1, null],
        ["Long 2", 2L, null],
        ["Decimal 0.5", 0.5m, null],
        ["Decimal 2.0", 2.0m, null],
    ];

    [TestMethod]
    [DynamicData(nameof(ToBooleanOfANumberCases))]
    public void ToBoolean_OfANumber_IsTrueForOneFalseForZeroAndNullOtherwise(string argumentDescription, object argument, bool? expected)
    {
        var operators = Operators();
        var actual = argument switch
        {
            int i => operators.ConvertIntegerToBoolean(i),
            long l => operators.ConvertLongToBoolean(l),
            decimal d => operators.ConvertDecimalToBoolean(d),
            _ => throw new ArgumentException($"Not a number: {argument}", nameof(argument)),
        };

        Assert.AreEqual(expected, actual, argumentDescription);
    }

    #endregion

    #region ToDate

    /// <summary>
    /// "The operator expects the string to be formatted using the ISO-8601 date representation: YYYY-MM-DD [...] Note
    /// that the operator can take datetime formatted strings and will ignore the time portions." A string that is not
    /// a valid date, nor a date time whose components are each in range, gives null, and so does a date followed by a
    /// <c>T</c> with no hour after it. The date is the one written, so it is given even when the instant the date time
    /// names, once its offset is applied, falls outside <c>0001-01-01</c> to <c>9999-12-31</c>.
    /// </summary>
    internal static IEnumerable<object?[]> ToDateCases =>
    [
        ["Year precision '2014'", "2014", "2014"],
        ["Month precision '2014-01'", "2014-01", "2014-01"],
        ["Day precision '2014-01-01'", "2014-01-01", "2014-01-01"],
        ["DateTime '2014-01-01T12:30:00'", "2014-01-01T12:30:00", "2014-01-01"],
        ["DateTime '2014-01-01T12:30:00.000Z'", "2014-01-01T12:30:00.000Z", "2014-01-01"],
        ["DateTime '2014-01-01T23:30:00-05:00', whose date in UTC is the next day", "2014-01-01T23:30:00-05:00", "2014-01-01"],
        ["DateTime '0001-01-01T00:00:00+01:00', before the minimum in UTC", "0001-01-01T00:00:00+01:00", "0001-01-01"],
        ["DateTime '9999-12-31T23:59:59.999-13:00', after the maximum in UTC", "9999-12-31T23:59:59.999-13:00", "9999-12-31"],
        ["Month 13 '2014-13-01'", "2014-13-01", null],
        ["February 30 '2014-02-30'", "2014-02-30", null],
        ["Slashes '2014/01/01'", "2014/01/01", null],
        ["DateTime with hour 25 '2014-01-01T25:00:00'", "2014-01-01T25:00:00", null],
        ["DateTime with offset -13:30 '2014-01-01T10:00:00-13:30'", "2014-01-01T10:00:00-13:30", null],
        ["'abc'", "abc", null],
        ["A date followed by a T alone '2014-01-01T'", "2014-01-01T", null],
        ["A date followed by a T and an offset '2014-01-01T-05:00'", "2014-01-01T-05:00", null],
        ["A date followed by a T and Z '2014-01-01TZ'", "2014-01-01TZ", null],
        ["A date followed by a T and a positive offset '2014-01-01T+05:00'", "2014-01-01T+05:00", null],
        ["A date followed by a T and a minute '2014-01-01T:30'", "2014-01-01T:30", null],
        ["A date followed by a T and a one-digit hour '2014-01-01T1'", "2014-01-01T1", null],
        ["DateTime at hour precision '2014-01-01T12'", "2014-01-01T12", "2014-01-01"],
    ];

    [TestMethod]
    [DynamicData(nameof(ToDateCases))]
    public void ToDate_OfAString_GivesTheDateOfADateOrDateTimeStringAndNullOtherwise(string argumentDescription, string argument, string? expected) =>
        Assert.AreEqual(expected, Operators().ConvertStringToDate(argument)?.ToString(), argumentDescription);

    #endregion

    #region ToDateTime

    /// <summary>
    /// "The operator expects the string to be formatted using the ISO-8601 datetime representation:
    /// YYYY-MM-DDThh:mm:ss.fff(Z|((+|-)hh:mm)) [...] In addition, the string must be interpretable as a valid DateTime
    /// value. [...] If the input string is not formatted correctly, or does not represent a valid DateTime value, the
    /// result is null." Table 5-H bounds the hour to [0, 23], the minute and second to [0, 59], and the timezone
    /// offset to [-13.00, 14.00].
    /// </summary>
    internal static IEnumerable<object?[]> ToDateTimeCases =>
    [
        ["Day precision '2014-01-01'", "2014-01-01", new CqlDateTime(2014, 1, 1, null, null, null, null, null, null)],
        ["UTC '2014-01-01T14:30:00.0Z'", "2014-01-01T14:30:00.0Z", new CqlDateTime(2014, 1, 1, 14, 30, 0, 0, 0, 0)],
        ["Offset '2014-01-01T14:30:00.0-07:00'", "2014-01-01T14:30:00.0-07:00", new CqlDateTime(2014, 1, 1, 14, 30, 0, 0, -7, 0)],
        ["Offset '2014-01-01T14:30:00+05:30'", "2014-01-01T14:30:00+05:30", new CqlDateTime(2014, 1, 1, 14, 30, 0, null, 5, 30)],
        ["Largest offset '2014-01-01T23:59:59.999+14:00'", "2014-01-01T23:59:59.999+14:00", new CqlDateTime(2014, 1, 1, 23, 59, 59, 999, 14, 0)],
        ["Smallest offset '2014-01-01T00:00:00-13:00'", "2014-01-01T00:00:00-13:00", new CqlDateTime(2014, 1, 1, 0, 0, 0, null, -13, 0)],
        ["Minimum '0001-01-01T00:00:00.000Z'", "0001-01-01T00:00:00.000Z", new CqlDateTime(1, 1, 1, 0, 0, 0, 0, 0, 0)],
        ["Maximum '9999-12-31T23:59:59.999Z'", "9999-12-31T23:59:59.999Z", new CqlDateTime(9999, 12, 31, 23, 59, 59, 999, 0, 0)],
        ["Hour 25 '2014-01-01T25:00:00Z'", "2014-01-01T25:00:00Z", null],
        ["Hour 24 '2014-01-01T24:00:00'", "2014-01-01T24:00:00", null],
        ["Minute 61 '2014-01-01T10:61:00'", "2014-01-01T10:61:00", null],
        ["Second 60 '2014-01-01T10:00:60'", "2014-01-01T10:00:60", null],
        ["Offset +15:00 '2014-01-01T10:00:00+15:00'", "2014-01-01T10:00:00+15:00", null],
        ["Offset +14:30 '2014-01-01T10:00:00+14:30'", "2014-01-01T10:00:00+14:30", null],
        ["Offset +14:01 '2014-01-01T10:00:00+14:01'", "2014-01-01T10:00:00+14:01", null],
        ["Offset -13:30 '2014-01-01T10:00:00-13:30'", "2014-01-01T10:00:00-13:30", null],
        ["Offset -14:00 '2014-01-01T10:00:00-14:00'", "2014-01-01T10:00:00-14:00", null],
        ["Offset minute 60 '2014-01-01T10:00:00+05:60'", "2014-01-01T10:00:00+05:60", null],
        ["Before the minimum in UTC '0001-01-01T00:00:00+01:00'", "0001-01-01T00:00:00+01:00", null],
        ["After the maximum in UTC '9999-12-31T23:00:00-05:00'", "9999-12-31T23:00:00-05:00", null],
        ["After the maximum in UTC '9999-12-31T23:59:59.999-13:00'", "9999-12-31T23:59:59.999-13:00", null],
        ["February 30 '2014-02-30T10:00:00'", "2014-02-30T10:00:00", null],
        ["Slashes '2014/01/01T12:05:05.955Z'", "2014/01/01T12:05:05.955Z", null],
        ["'abc'", "abc", null],
        ["A date followed by a T alone '2014-01-01T'", "2014-01-01T", null],
        ["A date followed by a T and an offset '2014-01-01T-05:00'", "2014-01-01T-05:00", null],
        ["A date followed by a T and Z '2014-01-01TZ'", "2014-01-01TZ", null],
        ["A date followed by a T and a positive offset '2014-01-01T+05:00'", "2014-01-01T+05:00", null],
        ["A date followed by a T and a minute '2014-01-01T:30'", "2014-01-01T:30", null],
        ["A date followed by a T and a one-digit hour '2014-01-01T1'", "2014-01-01T1", null],
    ];

    [TestMethod]
    [DynamicData(nameof(ToDateTimeCases))]
    public void ToDateTime_OfAString_GivesTheDateTimeOfAValidStringAndNullOtherwise(string argumentDescription, string argument, CqlDateTime? expected) =>
        Assert.AreEqual(Components(expected), Components(Operators().ConvertStringToDateTime(argument)), argumentDescription);

    internal static (int, int?, int?, int?, int?, int?, int?, int?, int?)? Components(CqlDateTime? dateTime) =>
        dateTime?.Value is { } v
            ? (v.Year, v.Month, v.Day, v.Hour, v.Minute, v.Second, v.Millisecond, v.OffsetHour, v.OffsetMinute)
            : null;

    /// <summary>
    /// The string conversion and the DateTime operator take the timezone offset from the same range, Table 5-H's
    /// [-13.00, 14.00]: a string gives a DateTime exactly when the DateTime operator accepts the same components, and
    /// then the same DateTime.
    /// </summary>
    [TestMethod]
    [DataRow("-14:00", "-14", DisplayName = "-14:00")]
    [DataRow("-13:30", "-13.5", DisplayName = "-13:30")]
    [DataRow("-13:00", "-13", DisplayName = "-13:00")]
    [DataRow("-05:30", "-5.5", DisplayName = "-05:30")]
    [DataRow("+14:00", "14", DisplayName = "+14:00")]
    [DataRow("+14:30", "14.5", DisplayName = "+14:30")]
    public void ToDateTime_OfAString_AcceptsTheOffsetsTheDateTimeOperatorAccepts(string offset, string offsetInHours)
    {
        var operators = Operators();

        var fromString = operators.ConvertStringToDateTime($"2014-01-01T10:00:00.000{offset}");
        CqlDateTime? fromComponents;
        try
        {
            fromComponents = operators.DateTime(2014, 1, 1, 10, 0, 0, 0, decimal.Parse(offsetInHours, CultureInfo.InvariantCulture));
        }
        catch (CqlException<CqlInvalidDateTimeComponentsError>)
        {
            fromComponents = null;
        }

        Assert.AreEqual(Components(fromComponents), Components(fromString));
    }

    #endregion

    #region ToDecimal

    /// <summary>
    /// "The operator accepts strings using the following format: (+|-)?#0(.0#)? Meaning an optional polarity
    /// indicator, followed by any number of digits (including none), followed by at least one digit, followed
    /// optionally by a decimal point, at least one digit, and any number of additional digits (including none)."
    /// </summary>
    internal static IEnumerable<object?[]> ToDecimalCases =>
    [
        ["'-0.1'", "-0.1", -0.1m],
        ["'+25.5'", "+25.5", 25.5m],
        ["'1'", "1", 1m],
        ["'007.50'", "007.50", 7.5m],
        ["Integer part only, many digits", "12345678901234567890", 12345678901234567890m],
        ["Surrounding spaces ' 1 '", " 1 ", null],
        ["Leading space ' 1'", " 1", null],
        ["Trailing space '1 '", "1 ", null],
        ["Thousands separator '1,000'", "1,000", null],
        ["Trailing sign '1-'", "1-", null],
        ["No digit before the point '.5'", ".5", null],
        ["No digit after the point '1.'", "1.", null],
        ["Two polarity indicators '+-0.1'", "+-0.1", null],
        ["Exponent '1e3'", "1e3", null],
        ["Two points '1.5.3'", "1.5.3", null],
        ["Sign only '-'", "-", null],
        ["Empty string", "", null],
        ["'abc'", "abc", null],
        ["Outside the Decimal range", "99999999999999999999999999999999", null],
    ];

    [TestMethod]
    [DynamicData(nameof(ToDecimalCases))]
    public void ToDecimal_OfAString_AcceptsOnlyTheSpecificationsFormat(string argumentDescription, string argument, decimal? expected) =>
        Assert.AreEqual(expected, Operators().ConvertStringToDecimal(argument), argumentDescription);

    #endregion

    #region ToInteger

    /// <summary>
    /// "The operator accepts strings using the following format: (+|-)?#0 Meaning an optional polarity indicator,
    /// followed by any number of digits (including none), followed by at least one digit. [...] the integer value
    /// returned by this operator must be a valid value in the range representable for Integer values in CQL."
    /// </summary>
    internal static IEnumerable<object?[]> ToIntegerOfAStringCases =>
    [
        ["'-25'", "-25", -25],
        ["'+25'", "+25", 25],
        ["'0'", "0", 0],
        ["'007'", "007", 7],
        ["Integer maximum", "2147483647", int.MaxValue],
        ["Integer minimum", "-2147483648", int.MinValue],
        ["Surrounding spaces ' 1 '", " 1 ", null],
        ["Leading tab '\\t1'", "\t1", null],
        ["Thousands separator '1,000'", "1,000", null],
        ["Trailing sign '1-'", "1-", null],
        ["Decimal '1.0'", "1.0", null],
        ["Two polarity indicators '+-1'", "+-1", null],
        ["Sign only '+'", "+", null],
        ["Empty string", "", null],
        ["'one'", "one", null],
        ["Above the Integer maximum", "2147483648", null],
    ];

    [TestMethod]
    [DynamicData(nameof(ToIntegerOfAStringCases))]
    public void ToInteger_OfAString_AcceptsOnlyTheSpecificationsFormat(string argumentDescription, string argument, int? expected) =>
        Assert.AreEqual(expected, Operators().ConvertStringToInteger(argument), argumentDescription);

    /// <summary>
    /// "If the input is a Long value that can be represented within the range of Integer values, the result is the
    /// Integer value; otherwise, the result is null."
    /// </summary>
    private static IEnumerable<object?[]> ToIntegerOfALongCases =>
    [
        ["5", 5L, 5],
        ["-5", -5L, -5],
        ["Integer maximum", (long)int.MaxValue, int.MaxValue],
        ["Integer minimum", (long)int.MinValue, int.MinValue],
        ["3000000000", 3000000000L, null],
        ["Integer maximum + 1", (long)int.MaxValue + 1, null],
        ["Integer minimum - 1", (long)int.MinValue - 1, null],
        ["Long maximum", long.MaxValue, null],
    ];

    [TestMethod]
    [DynamicData(nameof(ToIntegerOfALongCases))]
    public void ToInteger_OfALong_IsNullOutsideTheIntegerRange(string argumentDescription, long argument, int? expected) =>
        Assert.AreEqual(expected, Operators().ConvertLongToInteger(argument), argumentDescription);

    #endregion

    #region ToLong

    /// <summary>
    /// "The operator accepts strings using the following format: (+|-)?#0 [...] Note that the long value returned by
    /// this operator must be a valid value in the range representable for Long values in CQL."
    /// </summary>
    internal static IEnumerable<object?[]> ToLongCases =>
    [
        ["'-1'", "-1", -1L],
        ["'+1'", "+1", 1L],
        ["Long maximum", "9223372036854775807", long.MaxValue],
        ["Long minimum", "-9223372036854775808", long.MinValue],
        ["Surrounding spaces ' 1 '", " 1 ", null],
        ["Thousands separator '1,000'", "1,000", null],
        ["Trailing sign '1-'", "1-", null],
        ["Decimal '1.0'", "1.0", null],
        ["Empty string", "", null],
        ["'one'", "one", null],
        ["Above the Long maximum", "9223372036854775808", null],
    ];

    [TestMethod]
    [DynamicData(nameof(ToLongCases))]
    public void ToLong_OfAString_AcceptsOnlyTheSpecificationsFormat(string argumentDescription, string argument, long? expected) =>
        Assert.AreEqual(expected, Operators().ConvertStringToLong(argument), argumentDescription);

    #endregion

    #region ToQuantity

    /// <summary>
    /// "the operator accepts strings using the following format: (+|-)?#0(.0#)?('&lt;unit&gt;')? Meaning an optional
    /// polarity indicator, followed by any number of digits (including none) followed by at least one digit,
    /// optionally followed by a decimal point, at least one digit, and any number of additional digits, all optionally
    /// followed by a unit designator as a string literal [...]. Spaces are allowed between the quantity value and the
    /// unit designator." A quantity without a unit designator has the default unit '1'.
    /// </summary>
    internal static IEnumerable<object?[]> ToQuantityCases =>
    [
        ["\"5.5 'cm'\"", "5.5 'cm'", new CqlQuantity(5.5m, "cm")],
        ["\"-0.1 'mg'\"", "-0.1 'mg'", new CqlQuantity(-0.1m, "mg")],
        ["\"+2 'mg'\"", "+2 'mg'", new CqlQuantity(2m, "mg")],
        ["No unit '5'", "5", new CqlQuantity(5m, "1")],
        ["No space before the unit \"5'mg'\"", "5'mg'", new CqlQuantity(5m, "mg")],
        ["Several spaces before the unit \"5   'mg'\"", "5   'mg'", new CqlQuantity(5m, "mg")],
        ["Calendar duration \"3 'months'\"", "3 'months'", new CqlQuantity(3m, "months")],
        ["Unit with a colon \"5 '{beats:min}'\"", "5 '{beats:min}'", new CqlQuantity(5m, "{beats:min}")],
        ["Unclosed quote \"444 'cm\"", "444 'cm", null],
        ["Unopened quote \"444 cm'\"", "444 cm'", null],
        ["Unquoted unit '5 mg'", "5 mg", null],
        ["Empty unit \"5 ''\"", "5 ''", null],
        ["Quote inside the unit \"5 'm'g'\"", "5 'm'g'", null],
        ["Text after the unit \"5 'mg' x\"", "5 'mg' x", null],
        ["Leading space \" 5 'mg'\"", " 5 'mg'", null],
        ["Trailing space \"5 'mg' \"", "5 'mg' ", null],
        ["Trailing space without a unit '5 '", "5 ", null],
        ["No digit before the point \".5 'mg'\"", ".5 'mg'", null],
        ["Thousands separator \"1,000 'mg'\"", "1,000 'mg'", null],
        ["Unit only \"'mg'\"", "'mg'", null],
        ["Empty string", "", null],
        ["'abc'", "abc", null],
    ];

    [TestMethod]
    [DynamicData(nameof(ToQuantityCases))]
    public void ToQuantity_OfAString_AcceptsOnlyTheSpecificationsFormat(string argumentDescription, string argument, CqlQuantity? expected) =>
        Assert.AreEqual(Components(expected), Components(Operators().ConvertStringToQuantity(argument)), argumentDescription);

    internal static (decimal?, string?)? Components(CqlQuantity? quantity) =>
        quantity is null ? null : (quantity.value, quantity.unit);

    /// <summary>
    /// The unit designator must specify "a valid, case-sensitive UCUM unit of measure or calendar duration keyword".
    /// </summary>
    [TestMethod]
    [Ignore("The unit designator is not yet checked against UCUM or the calendar duration keywords (#1782).")]
    public void ToQuantity_OfAStringWithAUnitThatIsNotUcum_IsNull() =>
        Operators().ConvertStringToQuantity("5 'foo'").Should().BeNull();

    #endregion

    #region ToString

    /// <summary>
    /// ToString gives a DateTime as YYYY-MM-DDThh:mm:ss.fff(+|-)hh:mm, cut off at the precision of the value: an offset
    /// is written with a sign, hours and minutes, a zero offset as +00:00 rather than the ISO 8601 Z.
    /// </summary>
    private static IEnumerable<object?[]> ToStringOfADateTimeCases =>
    [
        ["offset 0", new CqlDateTime(2000, 1, 1, 15, 25, 25, 300, 0, 0), "2000-01-01T15:25:25.300+00:00"],
        ["offset +05:30", new CqlDateTime(2000, 1, 1, 15, 25, 25, 300, 5, 30), "2000-01-01T15:25:25.300+05:30"],
        ["offset -07:00", new CqlDateTime(2000, 1, 1, 15, 25, 25, 300, -7, 0), "2000-01-01T15:25:25.300-07:00"],
        ["offset -00:30", new CqlDateTime(2000, 1, 1, 15, 25, 25, 300, 0, -30), "2000-01-01T15:25:25.300-00:30"],
        ["offset 0, minute precision", new CqlDateTime(2000, 1, 1, 15, 25, null, null, 0, 0), "2000-01-01T15:25+00:00"],
        ["offset 0, hour precision", new CqlDateTime(2000, 1, 1, 15, null, null, null, 0, 0), "2000-01-01T15+00:00"],
        ["day precision", new CqlDateTime(2000, 1, 1, null, null, null, null, null, null), "2000-01-01"],
        ["month precision", new CqlDateTime(2000, 1, null, null, null, null, null, null, null), "2000-01"],
        ["year precision", new CqlDateTime(2000, null, null, null, null, null, null, null, null), "2000"],
    ];

    [TestMethod]
    [DynamicData(nameof(ToStringOfADateTimeCases))]
    public void ToString_OfADateTime_WritesTheOffsetAsHoursAndMinutes(
        string argumentDescription, CqlDateTime argument, string expected)
    {
        var text = Operators().ConvertDateTimeToString(argument);
        Assert.AreEqual(expected, text, argumentDescription);
        AssertReadsBackAs(argument, text, argumentDescription);
    }

    /// <summary>
    /// A DateTime that ToDateTime read from a string is written in the same format as any other, whichever way the
    /// string wrote its offset and its fraction of a second.
    /// </summary>
    private static IEnumerable<object?[]> ToStringOfAParsedDateTimeCases =>
    [
        ["2000-01-01T15:25:25.300Z", "2000-01-01T15:25:25.300+00:00"],
        ["2000-01-01T15:25:25.300+00:00", "2000-01-01T15:25:25.300+00:00"],
        ["2000-01-01T15:25:25.300-00:00", "2000-01-01T15:25:25.300+00:00"],
        ["2000-01-01T15:25:25.300+00", "2000-01-01T15:25:25.300+00:00"],
        ["2000-01-01T15:25:25.300-07", "2000-01-01T15:25:25.300-07:00"],
        ["2000-01-01T15:25:25.300+05:30", "2000-01-01T15:25:25.300+05:30"],
        ["2000-01-01T15:25:25.3Z", "2000-01-01T15:25:25.300+00:00"],
        ["2000-01-01T15:25:25.123456Z", "2000-01-01T15:25:25.123+00:00"],
        ["2000-01-01T15:25Z", "2000-01-01T15:25+00:00"],
        ["2000-01-01T15:Z", "2000-01-01T15+00:00"],
        ["2000-01-01T15Z", "2000-01-01T15+00:00"],
        ["2000-01-01", "2000-01-01"],
    ];

    [TestMethod]
    [DynamicData(nameof(ToStringOfAParsedDateTimeCases))]
    public void ToString_OfADateTimeReadFromAString_WritesTheSameFormat(string source, string expected)
    {
        var argument = Operators().ConvertStringToDateTime(source);
        Assert.IsNotNull(argument, source);
        var text = Operators().ConvertDateTimeToString(argument);
        Assert.AreEqual(expected, text, source);
        AssertReadsBackAs(argument, text, source);
    }

    /// <summary>
    /// ToDateTime reads <paramref name="text"/> back as <paramref name="expected"/>: the same components at the same
    /// precision, the offset included.
    /// </summary>
    private static void AssertReadsBackAs(CqlDateTime expected, string? text, string message) =>
        Assert.AreEqual(expected.Value, Operators().ConvertStringToDateTime(text)?.Value, message);

    [TestMethod]
    public void ToString_OfANullDateTime_IsNull() =>
        Assert.IsNull(Operators().ConvertDateTimeToString(null));

    #endregion

    #region ToTime

    /// <summary>
    /// "The operator expects the string to be formatted using ISO-8601 time representation hh:mm:ss.fff [...] In
    /// addition, the string must be interpretable as a valid time-of-day value. [...] If the input string is not
    /// formatted correctly, or does not represent a valid time-of-day value, the result is null." Table 5-H bounds the
    /// hour to [0, 23], the minute and second to [0, 59]. A Time has no timezone offset ("Only DateTime values may
    /// specify a timezone offset", Author's Guide, "Date, DateTime, and Time Values"), so a string with one is not
    /// formatted correctly.
    /// </summary>
    internal static IEnumerable<object?[]> ToTimeCases =>
    [
        ["'14:30:00.0'", "14:30:00.0", new CqlTime(14, 30, 0, 0, null, null)],
        ["'T14:30:00.0'", "T14:30:00.0", new CqlTime(14, 30, 0, 0, null, null)],
        ["Minute precision '14:30'", "14:30", new CqlTime(14, 30, null, null, null, null)],
        ["Minimum '00:00:00.000'", "00:00:00.000", new CqlTime(0, 0, 0, 0, null, null)],
        ["Maximum '23:59:59.999'", "23:59:59.999", new CqlTime(23, 59, 59, 999, null, null)],
        ["Offset 'T14:30:00.0+05:30'", "T14:30:00.0+05:30", null],
        ["Offset 'T14:30:00.0-05:45'", "T14:30:00.0-05:45", null],
        ["Offset Z 'T14:30:00.0Z'", "T14:30:00.0Z", null],
        ["Offset +00:00 '14:30:00+00:00'", "14:30:00+00:00", null],
        ["Offset without minutes '14:30:00+05'", "14:30:00+05", null],
        ["Offset after minute precision '14:30Z'", "14:30Z", null],
        ["Largest offset '10:00:00+14:00'", "10:00:00+14:00", null],
        ["Smallest offset '10:00:00-13:00'", "10:00:00-13:00", null],
        ["Hour 25 '25:00:00'", "25:00:00", null],
        ["Hour 24 '24:00:00'", "24:00:00", null],
        ["Minute 61 '10:61'", "10:61", null],
        ["Second 60 '10:00:60'", "10:00:60", null],
        ["Offset +15:00 '10:00:00+15:00'", "10:00:00+15:00", null],
        ["Offset +14:30 '10:00:00+14:30'", "10:00:00+14:30", null],
        ["Offset -13:30 '10:00:00-13:30'", "10:00:00-13:30", null],
        ["Offset -14:00 '10:00:00-14:00'", "10:00:00-14:00", null],
        ["Dashes 'T14-30-00.0'", "T14-30-00.0", null],
        ["'abc'", "abc", null],
    ];

    [TestMethod]
    [DynamicData(nameof(ToTimeCases))]
    public void ToTime_OfAString_GivesTheTimeOfAValidStringAndNullOtherwise(string argumentDescription, string argument, CqlTime? expected) =>
        Assert.AreEqual(Components(expected), Components(Operators().ConvertStringToTime(argument)), argumentDescription);

    internal static (int, int?, int?, int?, int?, int?)? Components(CqlTime? time) =>
        time?.Value is { } v
            ? (v.Hour, v.Minute, v.Second, v.Millisecond, v.OffsetHour, v.OffsetMinute)
            : null;

    #endregion
}
