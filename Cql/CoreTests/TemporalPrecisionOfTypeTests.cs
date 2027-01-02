/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;
using Hl7.Cql.Primitives.Errors;
using Hl7.Cql.Runtime;

namespace CoreTests;

/// <summary>
/// The precisions of a Date and of a Time. CQL 1.5.3 Errata 2, Appendix B, Date and Time Operators, "Component From",
/// "Difference", "Duration" and the precision comparisons: "For Date values, precision must be one of: year, month, or
/// day", with weeks as well for difference and duration, and "For Time values, precision must be one of: hour, minute,
/// second, or millisecond". The operators are called directly, as ELM that another translator wrote reaches them.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class TemporalPrecisionOfTypeTests
{
    private static readonly CqlContext Context = FhirCqlContext.WithDataSource();

    private static CqlDate Date(string value) =>
        CqlDate.TryParse(value, out var date) ? date! : throw new ArgumentException(value);

    private static CqlTime Time(string value) =>
        CqlTime.TryParse(value, out var time) ? time! : throw new ArgumentException(value);

    private static void SignalsPrecisionError(Action call, string precision, string type)
    {
        var error = Assert.ThrowsException<CqlException<CqlUnsupportedTemporalPrecisionError>>(call).Error;
        Assert.AreEqual(new CqlUnsupportedTemporalPrecisionError(precision, type), error);
        Assert.IsInstanceOfType<ICqlEvaluationError>(error);
        StringAssert.Contains(error.GetMessage(), $"'{precision}'");
    }

    [TestMethod]
    [DataRow("year")]
    [DataRow("month")]
    [DataRow("week")]
    [DataRow("day")]
    public void Time_DatePrecision_SignalsAnError(string precision)
    {
        var operators = Context.Operators;
        var (low, high) = (Time("10:00"), Time("11:00"));

        SignalsPrecisionError(() => operators.DateTimeComponentFrom(low, precision), precision, "Time");
        SignalsPrecisionError(() => operators.DifferenceBetween(low, high, precision), precision, "Time");
        SignalsPrecisionError(() => operators.DurationBetween(low, high, precision), precision, "Time");
        SignalsPrecisionError(() => operators.SameAs(low, high, precision), precision, "Time");
        SignalsPrecisionError(() => operators.SameOrAfter(low, high, precision), precision, "Time");
        SignalsPrecisionError(() => operators.SameOrBefore(low, high, precision), precision, "Time");
    }

    [TestMethod]
    [DataRow("hour")]
    [DataRow("minute")]
    [DataRow("second")]
    [DataRow("millisecond")]
    public void Date_TimePrecision_SignalsAnError(string precision)
    {
        var operators = Context.Operators;
        var (low, high) = (Date("2020-01-01"), Date("2020-01-02"));

        SignalsPrecisionError(() => operators.DateTimeComponentFrom(low, precision), precision, "Date");
        SignalsPrecisionError(() => operators.DifferenceBetween(low, high, precision), precision, "Date");
        SignalsPrecisionError(() => operators.DurationBetween(low, high, precision), precision, "Date");
        SignalsPrecisionError(() => operators.SameAs(low, high, precision), precision, "Date");
        SignalsPrecisionError(() => operators.SameOrAfter(low, high, precision), precision, "Date");
        SignalsPrecisionError(() => operators.SameOrBefore(low, high, precision), precision, "Date");
    }

    [TestMethod]
    public void Date_WeekComponent_SignalsAnError() =>
        SignalsPrecisionError(() => Context.Operators.DateTimeComponentFrom(Date("2020-01-01"), "week"), "week", "Date");

    [TestMethod]
    public void UnsupportedPrecision_SignalsAnErrorForNullOperands()
    {
        var operators = Context.Operators;

        SignalsPrecisionError(() => operators.DateTimeComponentFrom((CqlTime?)null, "year"), "year", "Time");
        SignalsPrecisionError(() => operators.DifferenceBetween((CqlTime?)null, Time("11:00"), "day"), "day", "Time");
        SignalsPrecisionError(() => operators.DurationBetween(Date("2020-01-01"), (CqlDate?)null, "hour"), "hour", "Date");
    }

    [TestMethod]
    public void Time_ItsOwnPrecisions_GiveAValue()
    {
        var operators = Context.Operators;
        var (low, high) = (Time("10:15:30.250"), Time("11:45:50.750"));

        Assert.AreEqual(10, operators.DateTimeComponentFrom(low, "hour"));
        Assert.AreEqual(15, operators.DateTimeComponentFrom(low, "minute"));
        Assert.AreEqual(30, operators.DateTimeComponentFrom(low, "second"));
        Assert.AreEqual(250, operators.DateTimeComponentFrom(low, "millisecond"));
        Assert.AreEqual(1, operators.DifferenceBetween(low, high, "hour")?.CertainValue);
        Assert.AreEqual(90, operators.DurationBetween(low, high, "minute")?.CertainValue);
        Assert.IsNull(operators.DateTimeComponentFrom(low, null));
        Assert.IsNull(operators.DifferenceBetween(low, high, null));
    }

    [TestMethod]
    public void Date_ItsOwnPrecisions_GiveAValue()
    {
        var operators = Context.Operators;
        var (low, high) = (Date("2020-01-01"), Date("2020-03-15"));

        Assert.AreEqual(2020, operators.DateTimeComponentFrom(low, "year"));
        Assert.AreEqual(1, operators.DateTimeComponentFrom(low, "month"));
        Assert.AreEqual(1, operators.DateTimeComponentFrom(low, "day"));
        Assert.AreEqual(2, operators.DifferenceBetween(low, high, "month")?.CertainValue);
        Assert.AreEqual(10, operators.DurationBetween(low, high, "week")?.CertainValue);
        Assert.AreEqual(74, operators.DurationBetween(low, high, "day")?.CertainValue);
        Assert.IsNull(operators.DurationBetween(low, high, null));
    }

    [TestMethod]
    public void AgeOfADateInHours_StillGivesAValue() =>
        Assert.AreEqual(24, Context.Operators.CalculateAgeAt(Date("2020-01-01"), Date("2020-01-02"), "hour")?.CertainValue);
}
