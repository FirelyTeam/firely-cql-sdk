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
/// <c>Error</c> is thrown, or recorded on a context that asks for that, and every message reaches the listeners.
/// </summary>
[TestClass]
[TestCategory("UnitTest")]
public class MessageOperatorTests
{
    /// <summary>A context that records <c>Error</c> messages instead of throwing them.</summary>
    private static CqlContext Context()
    {
        var context = FhirCqlContext.WithDataSource();
        context.RecordMessageErrors = true;
        return context;
    }

    /// <summary>A context as the SDK creates it: an <c>Error</c> message stops the evaluation.</summary>
    private static CqlContext DefaultContext() => FhirCqlContext.WithDataSource();

    [TestMethod]
    public void NewContext_DoesNotRecordMessageErrors()
    {
        Assert.IsFalse(DefaultContext().RecordMessageErrors);
    }

    [TestMethod]
    [DataRow("Error")]
    [DataRow("error")]
    [DataRow("ERROR")]
    public void ErrorSeverity_ByDefault_IsThrownAndNotRecorded(string severity)
    {
        var context = DefaultContext();

        var exception = Assert.ThrowsExactly<CqlException<CqlMessageError>>(
            () => context.Operators.Message(4, "400", severity, "This is an error!"));

        Assert.AreEqual(4, exception.Error.Source);
        Assert.AreEqual("400", exception.Error.Code);
        Assert.AreEqual("This is an error!", exception.Error.Message);
        Assert.AreEqual("400: This is an error!", exception.Message);
        Assert.IsInstanceOfType<ICqlEvaluationError>(((CqlException)exception).Error);
        Assert.IsFalse(context.HasMessageErrors);
        Assert.AreEqual(0, context.MessageErrors.Count);
    }

    [TestMethod]
    [DataRow("Warning")]
    [DataRow("Message")]
    [DataRow("Trace")]
    [DataRow("information")]
    [DataRow(" Error")]
    [DataRow("")]
    [DataRow(null)]
    public void OtherSeverity_ByDefault_ReturnsSource(string? severity)
    {
        var context = DefaultContext();

        Assert.AreEqual("source", context.Operators.Message("source", "100", severity!, "text"));
    }

    [TestMethod]
    public void ErrorSeverity_ByDefault_TellsTheListenersBeforeItIsThrown()
    {
        var context = DefaultContext();
        var received = new List<MessageEventArgs>();
        context.MessageReceived += (_, e) => received.Add(e);

        Assert.ThrowsExactly<CqlException<CqlMessageError>>(
            () => context.Operators.Message(4, "400", "Error", "This is an error!"));

        Assert.AreEqual("400", received.Single().Code);
    }

    [TestMethod]
    public void ErrorSeverity_ByDefault_IsLoggedBeforeItIsThrown()
    {
        var logger = new RecordingLogger();
        var context = DefaultContext().AddMessageLogging(logger);

        Assert.ThrowsExactly<CqlException<CqlMessageError>>(
            () => context.Operators.Message(4, "400", "Error", "This is an error!"));

        CollectionAssert.AreEqual(new[] { LogLevel.Error }, logger.Levels);
    }

    [TestMethod]
    public void RecordedErrors_StayReadable_AfterRecordingIsSwitchedOff()
    {
        var context = Context();
        context.Operators.Message(1, "first", "Error", "a");

        context.RecordMessageErrors = false;

        Assert.AreEqual("first", context.MessageErrors.Single().Code);
    }

    [TestMethod]
    public void StoppedDefinition_IsNotCached_AndIsEvaluatedAgain()
    {
        var context = DefaultContext();
        context.UseNewCache();
        ICqlContextInternals internals = context;
        var evaluations = 0;
        int Guard() => internals.GetOrCompute(42L, c =>
        {
            evaluations++;
            return c.Operators.Message(4, "guard", "Error", "bad data");
        });

        Assert.ThrowsExactly<CqlException<CqlMessageError>>(() => Guard());
        Assert.ThrowsExactly<CqlException<CqlMessageError>>(() => Guard());

        Assert.AreEqual(2, evaluations);
    }

    [TestMethod]
    public void RecordMessageErrors_CanBeSwitchedOffAgain()
    {
        var context = Context();
        context.RecordMessageErrors = false;

        Assert.ThrowsExactly<CqlException<CqlMessageError>>(
            () => context.Operators.Message(4, "400", "Error", "This is an error!"));
    }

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
        const int perThread = 100;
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
    [DataRow("", "no code", "no code")]
    [DataRow(null, "no code", "no code")]
    [DataRow("400", null, "400")]
    [DataRow("400", "", "400")]
    [DataRow(null, null, "A CQL Message of severity Error was reported without a code or a message.")]
    public void GetMessage_LeavesOutAMissingCode(string? code, string? message, string expected)
    {
        var context = Context();
        context.Operators.Message(1, code!, "Error", message!);

        Assert.AreEqual(expected, context.MessageErrors.Single().GetMessage());
    }

    [TestMethod]
    public void MessageErrors_KeepsAtMostTheMaximum()
    {
        var context = Context();

        for (var i = 0; i < CqlContext.MaxRecordedMessageErrors + 10; i++)
            context.Operators.Message(i, $"{i}", "Error", "many");

        var errors = context.MessageErrors;
        Assert.IsTrue(context.HasMessageErrors);
        Assert.AreEqual(CqlContext.MaxRecordedMessageErrors, errors.Count);
        Assert.AreEqual("0", errors.First().Code);
        Assert.AreEqual($"{CqlContext.MaxRecordedMessageErrors - 1}", errors.Last().Code);
    }

    [TestMethod]
    public void MessageErrors_ReportedFromSeveralThreadsBeyondTheMaximum_KeepsExactlyTheMaximum()
    {
        const int threads = 8;
        var context = Context();

        Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, t =>
        {
            for (var i = 0; i < CqlContext.MaxRecordedMessageErrors; i++)
                context.Operators.Message(i, $"{t}-{i}", "Error", "concurrent");
        });

        Assert.AreEqual(CqlContext.MaxRecordedMessageErrors, context.MessageErrors.Count);
    }

    [TestMethod]
    public void HasMessageErrors_IsNeverTrueWhileMessageErrorsIsEmpty()
    {
        for (var round = 0; round < 20_000; round++)
        {
            var context = Context();
            var emptyWhileReported = false;
            using var start = new Barrier(2);
            var reader = Task.Run(() =>
            {
                start.SignalAndWait();
                for (var i = 0; i < 50; i++)
                {
                    if (context.HasMessageErrors && context.MessageErrors.Count == 0)
                        emptyWhileReported = true;
                }
            });
            start.SignalAndWait();
            context.Operators.Message(1, "first", "Error", "a");
            reader.Wait();

            Assert.IsFalse(emptyWhileReported, $"round {round}");
        }
    }

    [TestMethod]
    public void UseNewCache_KeepsTheErrors()
    {
        var context = Context();
        context.Operators.Message(1, "first", "Error", "a");

        context.UseNewCache();

        Assert.AreEqual("first", context.MessageErrors.Single().Code);
    }

    [TestMethod]
    public void DontUseCaching_KeepsTheErrors()
    {
        var context = Context();
        context.Operators.Message(1, "first", "Error", "a");

        context.DontUseCaching();

        Assert.AreEqual("first", context.MessageErrors.Single().Code);
    }

    [TestMethod]
    public void CachedDefinition_ReportsItsErrorOnce_AndAgainOnceTheCacheIsReplaced()
    {
        var context = Context();
        context.UseNewCache();
        ICqlContextInternals internals = context;
        int Guard() => internals.GetOrCompute(42L, c => c.Operators.Message(4, "guard", "Error", "bad data"));

        Guard();
        Guard();
        Assert.AreEqual(1, context.MessageErrors.Count);

        // Clearing the errors alone leaves the cached result: the definition is not evaluated again.
        context.ClearMessageErrors();
        Guard();
        Assert.IsFalse(context.HasMessageErrors);

        context.ClearMessageErrors();
        context.UseNewCache();
        Guard();
        Assert.AreEqual("guard", context.MessageErrors.Single().Code);
    }

    [TestMethod]
    [DataRow("Expected {low} to {high}")]
    [DataRow("unit {cells}")]
    [DataRow("bad json {\"a\":1}")]
    [DataRow("unbalanced { brace")]
    [DataRow("positional {0} {1}")]
    public void AddMessageLogging_WritesAMessageWithBracesAsItIs(string message)
    {
        var logger = new RecordingLogger();
        var context = Context().AddMessageLogging(logger);

        context.Operators.Message("source", "code", "Warning", message);

        CollectionAssert.AreEqual(new[] { message }, logger.Texts);
    }

    [TestMethod]
    public void AddMessageLogging_WithoutSeverity_LogsAtInformation()
    {
        var logger = new RecordingLogger();
        var context = Context().AddMessageLogging(logger);

        context.Operators.Message(1, "code", null!, "text");

        CollectionAssert.AreEqual(new[] { LogLevel.Information }, logger.Levels);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("Info")]
    [DataRow(" Error")]
    public void AddMessageLogging_WithAnUnknownSeverity_LogsAtInformation(string severity)
    {
        var logger = new RecordingLogger();
        var context = Context().AddMessageLogging(logger);

        context.Operators.Message(1, "code", severity, "text");

        CollectionAssert.AreEqual(new[] { LogLevel.Information }, logger.Levels);
        Assert.IsFalse(context.HasMessageErrors);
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

        public List<string> Texts { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Levels.Add(logLevel);
            Texts.Add(formatter(state, exception));
        }
    }
}
