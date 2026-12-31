/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Exceptions;

namespace Hl7.Cql.Compiler.Preprocessing;

/// <summary>
/// Collapses two functions of a library that have the same name, the same operand types and the same body into one,
/// keeping the first. QICore-based CQL has such pairs: functions that differ only by a QICore profile of the same
/// resource, which the ELM types as that resource. Two such functions that differ in anything that changes what a
/// call does cannot be told apart, so they are an error.
/// </summary>
/// <remarks>
/// <see cref="SameSignatureFunctions.FindDifference"/> says what the two functions are compared on.
/// </remarks>
internal class DuplicateOverloadCorrector(ILogger<DuplicateOverloadCorrector> logger)
{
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
                    if (SameSignatureFunctions.FindDifference(first, function) is { } difference)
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

    private static IEnumerable<(string, string)> Tags(FunctionDef function) =>
        (function.annotation ?? []).OfType<Annotation>()
                                   .SelectMany(annotation => annotation.t ?? [])
                                   .Select(tag => (tag.name, tag.value));
}
