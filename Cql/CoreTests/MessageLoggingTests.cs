/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;
using Hl7.Cql.Fhir;
using Hl7.Cql.Logging;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Primitives;

namespace CoreTests;

/// <summary>
/// Tests for <see cref="LoggingExtensions.AddMessageLogging"/>. §9.B Message: the severity is one of Trace, Message,
/// Warning or Error.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class MessageLoggingTests
{
    [TestMethod]
    [DataRow("Trace", LogLevel.Trace)]
    [DataRow("Message", LogLevel.Information)]
    [DataRow("Warning", LogLevel.Warning)]
    [DataRow("WARNING", LogLevel.Warning)]
    public void CqlSeverity_IsWrittenAtItsLevel(string severity, LogLevel expected)
    {
        var logger = new CapturingLogger();
        var context = FhirCqlContext.WithDataSource().AddMessageLogging(logger);

        context.Operators.Message(1, "code", severity, "text");

        CollectionAssert.AreEqual(new[] { (expected, "code") }, logger.Written);
    }

    /// <summary>An Error message stops the evaluation, and is written before it does.</summary>
    [TestMethod]
    [DataRow("Error")]
    [DataRow("error")]
    public void ErrorSeverity_IsWrittenAtError_BeforeItStopsTheEvaluation(string severity)
    {
        var logger = new CapturingLogger();
        var context = FhirCqlContext.WithDataSource().AddMessageLogging(logger);

        Assert.ThrowsExactly<CqlException<CqlMessageError>>(
            () => context.Operators.Message(1, "code", severity, "text"));

        CollectionAssert.AreEqual(new[] { (LogLevel.Error, "code") }, logger.Written);
    }

    /// <summary>The SDK reports a quantity it cannot convert with a Warning message and returns null.</summary>
    [TestMethod]
    public void SdkWarning_IsWritten()
    {
        var logger = new CapturingLogger();
        var context = FhirCqlContext.WithDataSource().AddMessageLogging(logger);

        var result = context.Operators.ConvertQuantity(new CqlQuantity(1m, "m"), "kg");

        Assert.IsNull(result);
        CollectionAssert.AreEqual(new[] { (LogLevel.Warning, "CqlOperators.TypeOperators.ConvertQuantity") }, logger.Written);
    }

    [TestMethod]
    public void ThroughALoggerFactory_ErrorIsWritten()
    {
        var logger = new CapturingLogger();
        using var factory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(new Provider(logger)));
        var context = FhirCqlContext.WithDataSource().AddMessageLogging(factory.CreateLogger("cql"));

        Assert.ThrowsExactly<CqlException<CqlMessageError>>(
            () => context.Operators.Message(1, "code", "Error", "text"));

        CollectionAssert.AreEqual(new[] { (LogLevel.Error, "code") }, logger.Written);
    }

    /// <summary>Records what a logger writes. Like the Console and Debug providers, it never writes <see cref="LogLevel.None"/>.</summary>
    private sealed class CapturingLogger : ILogger
    {
        public List<(LogLevel Level, string? Code)> Written { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Written.Add((logLevel, eventId.Name));
        }
    }

    private sealed class Provider(ILogger logger) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => logger;

        public void Dispose() { }
    }
}
