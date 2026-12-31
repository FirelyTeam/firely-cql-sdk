/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using System.Xml;
using Hl7.Cql.Compiler.Preprocessing;
using Hl7.Cql.Elm;

namespace CoreTests;

/// <summary>
/// The correctors pass the walker's context stack to <c>LogDebug</c>. Building that text costs an allocation per frame,
/// so they build it only when debug logging is enabled; otherwise the argument is empty.
/// </summary>
[TestClass]
public class PreprocessorDebugLoggingTests
{
    private static readonly XmlQualifiedName IntegerType = new("Integer", "urn:hl7-org:elm-types:r1");

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void MissingResultTypeSpecifierCorrector_BuildsTheContextStackOnlyWhenDebugIsEnabled(bool debugEnabled)
    {
        var literal = new Literal { value = "1", resultTypeName = IntegerType };
        var logger = new ExpressionKeyRecorder<MissingResultTypeSpecifierCorrector>(debugEnabled);

        new MissingResultTypeSpecifierCorrector(logger).Fix(LibraryWith(literal));

        literal.resultTypeSpecifier.Should().NotBeNull();
        AssertContextStack(logger.ExpressionKeys, debugEnabled);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void MissingResultTypeSpecifierCorrector_QueryReturningAnUntypedTuple_BuildsTheContextStackOnlyWhenDebugIsEnabled(bool debugEnabled)
    {
        // Types the return clause from the query, the tuple from the return clause, and the tuple's element values
        // from the tuple: three corrections, each logged.
        var tupleType = new TupleTypeSpecifier
        {
            element = [new TupleElementDefinition { name = "a", elementType = new NamedTypeSpecifier { name = IntegerType } }],
        };
        var value = new Literal { value = "1" };
        var query = new Query
        {
            resultTypeSpecifier = new ListTypeSpecifier { elementType = tupleType },
            @return = new ReturnClause { expression = new Hl7.Cql.Elm.Tuple { element = [new TupleElement { name = "a", value = value }] } },
        };
        var logger = new ExpressionKeyRecorder<MissingResultTypeSpecifierCorrector>(debugEnabled);

        new MissingResultTypeSpecifierCorrector(logger).Fix(LibraryWith(query));

        value.resultTypeSpecifier.Should().BeSameAs(tupleType.element[0].elementType);
        logger.ExpressionKeys.Should().HaveCount(3);
        AssertContextStack(logger.ExpressionKeys, debugEnabled);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PowerResultTypeCorrector_BuildsTheContextStackOnlyWhenDebugIsEnabled(bool debugEnabled)
    {
        var power = new Power
        {
            operand = [new Literal { value = "2", resultTypeName = IntegerType }, new Literal { value = "-3", resultTypeName = IntegerType }],
            resultTypeName = IntegerType,
        };
        var logger = new ExpressionKeyRecorder<PowerResultTypeCorrector>(debugEnabled);

        new PowerResultTypeCorrector(logger).Fix(LibraryWith(power));

        AssertContextStack(logger.ExpressionKeys, debugEnabled);
    }

    private static Library LibraryWith(Expression expression) => new()
    {
        identifier = new VersionedIdentifier { id = "Test", version = "1.0.0" },
        statements = [new ExpressionDef { name = "Value", expression = expression }],
    };

    private static void AssertContextStack(List<object?> expressionKeys, bool debugEnabled)
    {
        expressionKeys.Should().NotBeEmpty();
        if (debugEnabled)
            expressionKeys.Should().AllSatisfy(key => key.Should().BeOfType<string>().Which.Should().Contain("expression("));
        else
            expressionKeys.Should().AllSatisfy(key => key.Should().Be(""));
    }

    /// <summary>
    /// Records the <c>expressionKey</c> argument of every log call. <c>LogDebug</c> calls <see cref="Log{TState}"/>
    /// whether or not debug is enabled, so the argument is recorded either way.
    /// </summary>
    private sealed class ExpressionKeyRecorder<T>(bool debugEnabled) : ILogger<T>
    {
        public List<object?> ExpressionKeys { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.Debug || debugEnabled;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (state is IReadOnlyList<KeyValuePair<string, object?>> values)
            {
                foreach (var (key, value) in values)
                {
                    if (key == "expressionKey")
                        ExpressionKeys.Add(value);
                }
            }
        }
    }
}
