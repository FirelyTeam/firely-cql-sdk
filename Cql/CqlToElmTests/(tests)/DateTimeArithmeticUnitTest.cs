/*
 * Copyright (c) 2027, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;
using Hl7.Cql.Primitives.Errors;

namespace Hl7.Cql.CqlToElm.Test;

/// <summary>
/// Add and Subtract of a quantity whose unit the Date or Time does not support: "For Date values, the quantity unit
/// must be one of: years, months, weeks, or days" and "For Time values, the quantity unit must be one of: hours,
/// minutes, seconds, or milliseconds" (CQL 1.5.3 Errata 2, Appendix B, Date and Time Operators: Add and Subtract).
/// XmlTest does not run the conformance suite's cases for this, because they are marked <c>invalid</c>.
/// </summary>
[TestClass]
public class DateTimeArithmeticUnitTest : Base
{
    [TestMethod]
    [DataRow("@2014-01-01 + 24 hours")]
    [DataRow("@2014-01-01 + 1 minute")]
    [DataRow("@2014-01-01 + 1 second")]
    [DataRow("@2014-01-01 + 1 millisecond")]
    [DataRow("@2014-01 + 1 'h'")]
    public void AddTimeUnitToDate_ReportsTranslationError(string expression) =>
        CreateCqlToolkit().MakeLibraryFromExpression(expression, ["*time-based*"]);

    [TestMethod]
    [DataRow("@2014-01-01 - 1 hour", "Date")]
    [DataRow("@2014-01-01 - 1 millisecond", "Date")]
    [DataRow("@2014-01-01 - 1 'h'", "Date")]
    [DataRow("@T10:00 + 1 day", "Time")]
    [DataRow("@T10:00 + 2 days", "Time")]
    [DataRow("@T10:00 + 1 week", "Time")]
    [DataRow("@T10:00 + 1 'd'", "Time")]
    [DataRow("@T10:00 + 1 'wk'", "Time")]
    [DataRow("@T10:00 + 1 month", "Time")]
    [DataRow("@T10:00 + 1 year", "Time")]
    [DataRow("@T10:00 - 1 day", "Time")]
    [DataRow("@T10:00 - 1 week", "Time")]
    [DataRow("@T10:00 - 1 month", "Time")]
    [DataRow("@T10:00 - 1 year", "Time")]
    [DataRow("@T10:00 within 1 day of @T12:00", "Time")]
    [DataRow("@T10:00 1 day or less before @T12:00", "Time")]
    public void UnsupportedUnit_SignalsAnError(string expression, string type)
    {
        Exception? exception = null;
        try
        {
            Run(CreateCqlToolkit().Expression(expression), CreateTempLibrary());
        }
        catch (Exception e)
        {
            exception = e is TargetInvocationException { InnerException: { } inner } ? inner : e;
        }

        exception.Should().BeOfType<CqlException<CqlUnsupportedTemporalUnitError>>()
            .Which.Error.Type.Should().Be(type);
    }

    [TestMethod]
    [DataRow("@2014-01-01 + 1 day", "2014-01-02")]
    [DataRow("@2014-01-01 - 1 week", "2013-12-25")]
    [DataRow("@T10:00 + 1 hour", "11:00")]
    [DataRow("@T10:00 - 30 minutes", "09:30")]
    [DataRow("@T10:00:00.000 + 1 millisecond", "10:00:00.001")]
    public void SupportedUnit_GivesTheValue(string expression, string expected) =>
        Run(CreateCqlToolkit().Expression(expression), CreateTempLibrary())!.ToString().Should().Be(expected);
}
