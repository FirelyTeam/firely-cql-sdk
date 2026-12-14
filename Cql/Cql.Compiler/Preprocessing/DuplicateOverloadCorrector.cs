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
/// resource, which the ELM types as that resource. Two such functions whose bodies differ cannot be told apart, so
/// they are an error.
/// </summary>
/// <remarks>
/// Bodies are compared as ELM, ignoring <c>localId</c>, <c>locator</c> and <c>annotation</c>: the annotations hold
/// the CQL source text, which names the profile.
/// </remarks>
internal class DuplicateOverloadCorrector(ILogger<DuplicateOverloadCorrector> logger)
{
    private static readonly JsonSerializerOptions SerializerOptions = LibraryJsonSerializer.BuildSerializerOptions();
    private static readonly string[] IgnoredProperties = ["localId", "locator", "annotation"];

    public void Fix(Library library)
    {
        if (library.statements is not { Length: > 1 } statements)
            return;

        var firstBySignature = new Dictionary<IDefinitionElement, FunctionDef>(ExpressionSignatureComparer.Instance);
        var kept = new List<ExpressionDef>(statements.Length);
        foreach (var statement in statements)
        {
            if (statement is FunctionDef function)
            {
                if (firstBySignature.TryGetValue(function, out var first))
                {
                    if (!JsonNode.DeepEquals(Body(first), Body(function)))
                        throw new LibraryHasConflictingOverloads(library, first, function).ToException();

                    logger.LogInformation(
                        "Library '{Library}' declares function '{Function}' twice with the same operand types and body, at {First} and {Second}; the first is kept.",
                        library.VersionedLibraryIdentifier, function, first.locator, function.locator);
                    continue;
                }

                firstBySignature.Add(function, function);
            }

            kept.Add(statement);
        }

        if (kept.Count < statements.Length)
            library.statements = kept.ToArray();
    }

    private static JsonNode? Body(FunctionDef function)
    {
        var node = JsonSerializer.SerializeToNode<ExpressionDef>(function, SerializerOptions);
        RemoveIgnoredProperties(node);
        return node;
    }

    private static void RemoveIgnoredProperties(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var name in IgnoredProperties)
                    obj.Remove(name);
                foreach (var (_, child) in obj)
                    RemoveIgnoredProperties(child);
                break;
            case JsonArray array:
                foreach (var child in array)
                    RemoveIgnoredProperties(child);
                break;
        }
    }
}
