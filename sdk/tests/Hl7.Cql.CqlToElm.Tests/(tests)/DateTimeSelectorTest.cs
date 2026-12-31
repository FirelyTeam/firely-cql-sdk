/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;
using Hl7.Cql.Operators.Errors;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// The Date, DateTime and Time operators given components that do not form a value. XmlTest does not run the
/// conformance suite's cases for this, because they are marked <c>invalid</c>.
/// </summary>
[TestClass]
public class DateTimeSelectorTest : Base
{
    /// <summary>
    /// "No component may be specified at a precision below an unspecified precision" (CQL 1.5.3 Errata 2, Appendix B,
    /// Date and Time Operators: Date, DateTime and Time).
    /// </summary>
    [TestMethod]
    [DataRow("Date(2012, null, 1)", "Date")]
    [DataRow("DateTime(2012, 1, 1, 12, null, 0, 0, -7)", "DateTime")]
    [DataRow("Time(12, null, 0, 0)", "Time")]
    [DataRow("Time(12, null, null, 5)", "Time")]
    [DataRow("Time(12, 30, null, 5)", "Time")]
    public void ComponentBelowAMissingOne_SignalsAnError(string expression, string type) =>
        AssertInvalidComponents(expression, type);

    /// <summary>
    /// Time values lie "in the range @T00:00:00.0 to @T23:59:59.999" (CQL 1.5.3 Errata 2, Appendix B, Types: Time),
    /// Date values from @0001-01-01 to @9999-12-31.
    /// </summary>
    [TestMethod]
    [DataRow("Time(24, 0, 0, 0)", "Time")]
    [DataRow("Time(-1, 0)", "Time")]
    [DataRow("Time(12, 60)", "Time")]
    [DataRow("Time(12, 30, 60)", "Time")]
    [DataRow("Time(12, 30, 0, 1000)", "Time")]
    [DataRow("Date(2023, 2, 29)", "Date")]
    [DataRow("Date(1900, 2, 29)", "Date")]
    [DataRow("Date(2024, 2, 30)", "Date")]
    [DataRow("Date(2024, 4, 31)", "Date")]
    [DataRow("Date(2024, 13, 1)", "Date")]
    [DataRow("Date(0, 1, 1)", "Date")]
    [DataRow("Date(10000, 1, 1)", "Date")]
    public void ComponentOutOfRange_SignalsAnError(string expression, string type) =>
        AssertInvalidComponents(expression, type);

    [TestMethod]
    [DataRow("Date(2012, null, null)", "2012")]
    [DataRow("Date(2012, 5, null)", "2012-05")]
    [DataRow("Date(2012, 1, 1)", "2012-01-01")]
    [DataRow("Date(2023, 2, 15)", "2023-02-15")]
    [DataRow("Date(2024, 2, 29)", "2024-02-29")]
    [DataRow("Date(9999, 12, 31)", "9999-12-31")]
    [DataRow("Time(12, null, null, null)", "12")]
    [DataRow("Time(12, 30, null, null)", "12:30")]
    [DataRow("Time(12, 30, 15, null)", "12:30:15")]
    [DataRow("Time(0, 0, 0, 0)", "00:00:00.000")]
    [DataRow("Time(23, 59, 59, 999)", "23:59:59.999")]
    public void ValidComponents_GiveTheValue(string expression, string expected) =>
        Evaluate(expression)!.ToString().Should().Be(expected);

    [TestMethod]
    [DataRow("Date(null, 1, 1)")]
    [DataRow("Time(null, 1, 1, 1)")]
    public void MissingFirstComponent_GivesNull(string expression) =>
        Evaluate(expression).Should().BeNull();

    private static object? Evaluate(string expression) =>
        Run(CreateCqlToolkit().Expression(expression), CreateTempLibrary());

    private static void AssertInvalidComponents(string expression, string type)
    {
        Exception? exception = null;
        try
        {
            Evaluate(expression);
        }
        catch (Exception e)
        {
            exception = e is TargetInvocationException { InnerException: { } inner } ? inner : e;
        }

        exception.Should().BeOfType<CqlException<CqlInvalidDateTimeComponentsError>>()
            .Which.Error.Type.Should().Be(type);
    }
}
