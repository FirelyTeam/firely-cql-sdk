/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.Json;
using System.Text.Json.Nodes;
using Hl7.Cql.Elm;
using Hl7.Cql.Elm.Serialization;
using Hl7.Cql.Exceptions;

namespace Hl7.Cql.Compiler.Preprocessing;

/// <summary>
/// Collapses two functions of a library that have the same name, the same operand types and the same body into one,
/// keeping the first. QICore-based CQL has such pairs: functions that differ only by a QICore profile of the same
/// resource, which the ELM types as that resource. Two such functions that differ in anything that changes what a
/// call does cannot be told apart, so they are an error.
/// </summary>
/// <remarks>
/// <para>
/// The bodies are compared as ELM, ignoring <c>localId</c>, <c>locator</c> and <c>annotation</c> (the annotations hold
/// the CQL source text, which names the profile), and with the second function's operand references renamed, by
/// position, to the first function's operand names. How the operands are typed is not compared: the operand types are
/// the same, or the two would not have the same signature.
/// </para>
/// <para>
/// Access level, context, fluentness, being external and the result type are compared as well, and a difference in
/// any of them is an error that names it.
/// </para>
/// </remarks>
internal class DuplicateOverloadCorrector(ILogger<DuplicateOverloadCorrector> logger)
{
    private static readonly JsonSerializerOptions SerializerOptions = LibraryJsonSerializer.BuildSerializerOptions();
    private static readonly string[] IgnoredProperties = ["localId", "locator", "annotation"];
    private static readonly IReadOnlyDictionary<string, string> NoRenames = new Dictionary<string, string>();

    public void Fix(Library library)
    {
        if (library.statements is not { Length: > 1 } statements)
            return;

        var firstBySignature = new Dictionary<IDefinitionElement, FunctionDef>(ExpressionSignatureComparer.Instance);
        var kept = new List<ExpressionDef>(statements.Length);
        var dropped = new List<FunctionDef>();
        foreach (var statement in statements)
        {
            if (statement is FunctionDef function)
            {
                if (firstBySignature.TryGetValue(function, out var first))
                {
                    if (FindDifference(first, function) is { } difference)
                        throw new LibraryHasConflictingOverloads(library, first, function, difference).ToException();

                    if (!Tags(first).SequenceEqual(Tags(function)))
                        logger.LogWarning(
                            "Library '{Library}' declares function '{Function}' twice with different tags, at {First} and {Second}; the first function and its tags are kept.",
                            library.VersionedLibraryIdentifier, function, first.locator, function.locator);

                    dropped.Add(function);
                    continue;
                }

                firstBySignature.Add(function, function);
            }

            kept.Add(statement);
        }

        if (dropped.Count == 0)
            return;

        library.statements = kept.ToArray();
        logger.LogInformation(
            "Library '{Library}' declares {Count} function(s) a second time with the same operand types and body; the first of each is kept: {Functions}.",
            library.VersionedLibraryIdentifier, dropped.Count, string.Join(", ", dropped.Select(f => $"'{f}' at {f.locator}")));
    }

    internal static OverloadDifference? FindDifference(FunctionDef first, FunctionDef second)
    {
        if (first.accessLevel != second.accessLevel)
            return OverloadDifference.AccessLevel;
        if (first.context != second.context)
            return OverloadDifference.Context;
        if (first.fluent != second.fluent)
            return OverloadDifference.Fluent;
        if (first.external != second.external)
            return OverloadDifference.External;
        if (!Equals(first.GetTypeSpecifier(), second.GetTypeSpecifier()))
            return OverloadDifference.ResultType;

        var operandNames = new Dictionary<string, string>();
        foreach (var (from, to) in (second.operand ?? []).Zip(first.operand ?? []))
            if (from.name != to.name)
                operandNames.TryAdd(from.name, to.name);
        if (!JsonNode.DeepEquals(Body(first, NoRenames), Body(second, operandNames)))
            return OverloadDifference.Body;

        return null;
    }

    private static IEnumerable<(string, string)> Tags(FunctionDef function) =>
        (function.annotation ?? []).OfType<Annotation>()
                                   .SelectMany(annotation => annotation.t ?? [])
                                   .Select(tag => (tag.name, tag.value));

    private static JsonNode? Body(FunctionDef function, IReadOnlyDictionary<string, string> operandNames)
    {
        if (function.expression is null)
            return null;

        var node = JsonSerializer.SerializeToNode<Expression>(function.expression, SerializerOptions);
        Normalize(node, operandNames);
        return node;
    }

    private static void Normalize(JsonNode? node, IReadOnlyDictionary<string, string> operandNames)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var name in IgnoredProperties)
                    obj.Remove(name);
                if (obj["type"]?.GetValue<string>() == nameof(OperandRef)
                    && obj["name"]?.GetValue<string>() is { } operandName
                    && operandNames.TryGetValue(operandName, out var renamed))
                    obj["name"] = renamed;
                foreach (var (_, child) in obj)
                    Normalize(child, operandNames);
                break;
            case JsonArray array:
                foreach (var child in array)
                    Normalize(child, operandNames);
                break;
        }
    }
}
