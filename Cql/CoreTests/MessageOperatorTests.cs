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
using Hl7.Cql.Operators;
using Hl7.Cql.Operators.Errors;
using Hl7.Cql.Runtime;

namespace CoreTests;

/// <summary>
/// Tests for the run-time side of the CQL <c>Message</c> operator (spec §9.B, Message): a message of severity
/// <c>Error</c> is recorded on the context without being thrown, and every message reaches the listeners.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class MessageOperatorTests
{
    private static CqlContext Context() => FhirCqlContext.WithDataSource();

    [TestMethod]
    public void NewContext_HasNoMessageErrors()
    {
        var context = Context();

        Assert.IsFalse(context.HasMessageErrors);
        Assert.AreEqual(0, context.MessageErrors.Count);
    }

    [TestMethod]
    [DataRow("Error")]
    [DataRow("error")]
    [DataRow("ERROR")]
    public void ErrorSeverity_IsRecordedAndReturnsSource(string severity)
    {
        var context = Context();

        var result = context.Operators.Message(4, "400", severity, "This is an error!");

        Assert.AreEqual(4, result);
        Assert.IsTrue(context.HasMessageErrors);
        var error = context.MessageErrors.Single();
        Assert.AreEqual(4, error.Source);
        Assert.AreEqual("400", error.Code);
        Assert.AreEqual("This is an error!", error.Message);
        Assert.AreEqual("400: This is an error!", error.GetMessage());
    }

    [TestMethod]
    [DataRow("Warning")]
    [DataRow("Message")]
    [DataRow("Trace")]
    [DataRow("information")]
    [DataRow("")]
    [DataRow(null)]
    public void OtherSeverity_IsNotRecorded(string? severity)
    {
        var context = Context();

        var result = context.Operators.Message("source", "100", severity!, "text");

        Assert.AreEqual("source", result);
        Assert.IsFalse(context.HasMessageErrors);
        Assert.AreEqual(0, context.MessageErrors.Count);
    }

    [TestMethod]
    public void ErrorSeverity_WithNullSourceAndCode_IsRecorded()
    {
        var context = Context();

        var result = context.Operators.Message<object?>(null, null!, "Error", "no code");

        Assert.IsNull(result);
        var error = context.MessageErrors.Single();
        Assert.IsNull(error.Source);
        Assert.IsNull(error.Code);
        Assert.AreEqual("no code", error.GetMessage());
    }

    [TestMethod]
    public void Errors_AreKeptInTheOrderReported()
    {
        var context = Context();

        context.Operators.Message(1, "first", "Error", "a");
        context.Operators.Message(2, "skipped", "Warning", "b");
        context.Operators.Message(3, "second", "error", "c");

        CollectionAssert.AreEqual(
            new[] { "first", "second" },
            context.MessageErrors.Select(e => e.Code).ToArray());
    }

    [TestMethod]
    public void MessageErrors_IsASnapshot()
    {
        var context = Context();
        context.Operators.Message(1, "first", "Error", "a");

        var snapshot = context.MessageErrors;
        context.Operators.Message(2, "second", "Error", "b");

        Assert.AreEqual(1, snapshot.Count);
        Assert.AreEqual(2, context.MessageErrors.Count);
    }

    [TestMethod]
    public void ClearMessageErrors_ForgetsTheErrors()
    {
        var context = Context();
        context.Operators.Message(1, "first", "Error", "a");

        context.ClearMessageErrors();

        Assert.IsFalse(context.HasMessageErrors);
        Assert.AreEqual(0, context.MessageErrors.Count);

        context.Operators.Message(2, "second", "Error", "b");
        Assert.AreEqual("second", context.MessageErrors.Single().Code);
    }

    [TestMethod]
    public void ErrorSeverity_StillRaisesMessageReceived()
    {
        var context = Context();
        var received = new List<MessageEventArgs>();
        context.MessageReceived += (_, e) => received.Add(e);

        context.Operators.Message(4, "400", "Error", "This is an error!");

        var args = received.Single();
        Assert.AreEqual("Error", args.Severity);
        Assert.AreEqual("400", args.Code);
        Assert.AreEqual(4, args.Source);
    }

    [TestMethod]
    public void Errors_OfOneContext_AreNotSeenByAnother()
    {
        var first = Context();
        var second = Context();

        first.Operators.Message(1, "first", "Error", "a");

        Assert.IsTrue(first.HasMessageErrors);
        Assert.IsFalse(second.HasMessageErrors);
    }

    [TestMethod]
    public void Errors_ReportedFromSeveralThreads_AreAllRecorded()
    {
        const int threads = 8;
        const int perThread = 500;
        var context = Context();

        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, t =>
        {
            for (var i = 0; i < perThread; i++)
                context.Operators.Message(i, $"{t}-{i}", "Error", "concurrent");
        });

        var errors = context.MessageErrors;
        Assert.AreEqual(threads * perThread, errors.Count);
        Assert.AreEqual(threads * perThread, errors.Select(e => e.Code).Distinct().Count());
    }

    [TestMethod]
    public void MessageError_IsAnEvaluationError()
    {
        var context = Context();
        context.Operators.Message(1, "first", "Error", "a");

        ICqlError error = context.MessageErrors.Single();

        Assert.IsInstanceOfType<ICqlEvaluationError>(error);
    }

    [TestMethod]
    [DataRow("Error", LogLevel.Error)]
    [DataRow("error", LogLevel.Error)]
    [DataRow("Warning", LogLevel.Warning)]
    [DataRow("warning", LogLevel.Warning)]
    [DataRow("Message", LogLevel.Information)]
    [DataRow("information", LogLevel.Information)]
    [DataRow("debug", LogLevel.Debug)]
    [DataRow("Trace", LogLevel.Trace)]
    [DataRow("trace", LogLevel.Trace)]
    public void AddMessageLogging_MapsSeverityToLogLevel(string severity, LogLevel expected)
    {
        var logger = new RecordingLogger();
        var context = Context().AddMessageLogging(logger);

        context.Operators.Message(1, "code", severity, "text");

        CollectionAssert.AreEqual(new[] { expected }, logger.Levels);
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Levels.Add(logLevel);
    }
}
