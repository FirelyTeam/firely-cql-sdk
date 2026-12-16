/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.Json.Nodes;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.CqlToElm.Test.ElmComparison;

/// <summary>
/// Checks that the signature of every function call that has one names exactly one definition of the function it calls.
/// The ELM-to-C# compiler converts each argument of a call to the type its signature gives, so a signature naming another
/// overload changes what the generated code calls. The check needs no reference ELM.
/// </summary>
/// <remarks>
/// A call without a signature is not checked. This translator writes none on the model conversions it inserts itself,
/// such as calls to <c>FHIRHelpers.ToString</c>, so those are not covered. The calls it skips are counted, so that the
/// census report shows how many calls it covers; the comparison with the reference ELM reports a call that has no
/// signature where the reference writes one.
/// </remarks>
internal static class ElmSignatureCheck
{
    /// <summary>
    /// The outcome of checking the signatures of the function calls in one library.
    /// </summary>
    /// <param name="Problems">A line per call whose signature matches no definition, or more than one, of the function it names.</param>
    /// <param name="Checked">The number of calls whose signature was checked.</param>
    /// <param name="SkippedWithoutSignature">The number of calls not checked because they have no signature.</param>
    /// <param name="SkippedOutsideCorpus">The number of calls with a signature not checked because the library they call
    /// is not in the corpus.</param>
    public sealed record Result(IReadOnlyList<string> Problems, int Checked, int SkippedWithoutSignature, int SkippedOutsideCorpus);

    /// <summary>
    /// The problems with the signatures of the function calls in a library, in its statements and parameter defaults: a
    /// call whose signature matches no definition, or more than one, of the function it names. A call without a
    /// signature, or into a library that is not in <paramref name="librariesById"/>, is not checked.
    /// </summary>
    /// <param name="library">The normalized library whose calls are checked (see <see cref="ElmNormalizer"/>).</param>
    /// <param name="libraryId">The identifier of <paramref name="library"/>, as <paramref name="librariesById"/> names it.</param>
    /// <param name="librariesById">The normalized libraries of the corpus, by their identifier <c>Name-Version</c>.</param>
    public static IReadOnlyList<string> Problems(JsonObject library, string libraryId, IReadOnlyDictionary<string, JsonObject> librariesById) =>
        Check(library, libraryId, librariesById).Problems;

    /// <summary>
    /// Checks the signatures of the function calls in a library, as <see cref="Problems"/> describes, and counts the
    /// calls checked and skipped.
    /// </summary>
    /// <param name="library">The normalized library whose calls are checked (see <see cref="ElmNormalizer"/>).</param>
    /// <param name="libraryId">The identifier of <paramref name="library"/>, as <paramref name="librariesById"/> names it.</param>
    /// <param name="librariesById">The normalized libraries of the corpus, by their identifier <c>Name-Version</c>.</param>
    public static Result Check(JsonObject library, string libraryId, IReadOnlyDictionary<string, JsonObject> librariesById)
    {
        var includes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var include in (library["includes"]?["def"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if ((string?)include["localIdentifier"] is { } alias && (string?)include["path"] is { } name && Resolve(name, (string?)include["version"]) is { } id)
                includes.TryAdd(alias, id);
        }

        var problems = new List<string>();
        var checkedCalls = 0;
        var withoutSignature = 0;
        var outsideCorpus = 0;
        foreach (var statement in library["statements"]?["def"] as JsonArray ?? [])
            Walk(statement, new PathSegment(null, $"statements[{ElmNormalizer.DisplayKey(statement)}]"));
        foreach (var parameter in library["parameters"]?["def"] as JsonArray ?? [])
            Walk(parameter, new PathSegment(null, $"parameters[{ElmNormalizer.DisplayKey(parameter)}]"));
        return new Result(problems, checkedCalls, withoutSignature, outsideCorpus);

        // The corpus library an include names: by name and version, or, without a version, the one library of that name.
        string? Resolve(string name, string? version)
        {
            if (!string.IsNullOrEmpty(version))
                return CqlVersionedLibraryIdentifier.ParseFromIdentifierAndVersion(name, version).ToString();
            var candidates = librariesById.Keys.Where(k => LibraryName(k) == name).Take(2).ToList();
            return candidates.Count == 1 ? candidates[0] : null;
        }

        void Walk(JsonNode? node, PathSegment path)
        {
            switch (node)
            {
                case JsonObject o:
                    if (ElmNormalizer.TypeName(o) == "FunctionRef")
                    {
                        if (o["signature"] is JsonArray { Count: > 0 } signature)
                            CheckCall(o, signature, path);
                        else
                            withoutSignature++;
                    }
                    foreach (var (key, value) in o)
                        Walk(value, new PathSegment(path, key));
                    break;
                case JsonArray a:
                    for (var i = 0; i < a.Count; i++)
                        Walk(a[i], new PathSegment(path, i));
                    break;
            }
        }

        void CheckCall(JsonObject call, JsonArray signature, PathSegment path)
        {
            var name = (string?)call["name"];
            var targetId = (string?)call["libraryName"] is { } alias
                               ? includes.GetValueOrDefault(alias)
                               : libraryId;
            if (name is null || targetId is null || !librariesById.TryGetValue(targetId, out var target))
            {
                outsideCorpus++;
                return;
            }

            checkedCalls++;
            var matches = (target["statements"]?["def"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .Where(d => ElmNormalizer.TypeName(d) == "FunctionDef" && (string?)d["name"] == name)
                .Count(d => OperandTypes(d) is { } types && types.Count == signature.Count
                            && types.Zip(signature).All(p => JsonNode.DeepEquals(p.First, p.Second)));
            if (matches != 1)
            {
                var written = string.Join(", ", signature.Select(ElmNormalizer.DisplayType));
                problems.Add($"{path}: the call to {name}({written}) matches {matches} definitions of {name} in {targetId}");
            }
        }

        static IReadOnlyList<JsonNode?>? OperandTypes(JsonObject function) =>
            (function["operand"] as JsonArray ?? []).Select(o => o?["operandTypeSpecifier"]).ToList();
    }

    /// <summary>
    /// The library name of a corpus identifier <c>Name-Version</c>, or the whole identifier when it cannot be parsed.
    /// </summary>
    private static string LibraryName(string libraryId) =>
        CqlVersionedLibraryIdentifier.TryParse(libraryId, out var identifier) ? identifier.Identifier.ToString() : libraryId;

    /// <summary>
    /// One step of the path to a node, linked to the step before it, so that the path is formatted only for a call
    /// that has a problem.
    /// </summary>
    private sealed class PathSegment
    {
        private readonly PathSegment? _parent;
        private readonly string? _property;
        private readonly int _index;

        public PathSegment(PathSegment? parent, string property)
        {
            _parent = parent;
            _property = property;
        }

        public PathSegment(PathSegment parent, int index)
        {
            _parent = parent;
            _index = index;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            var segments = new Stack<PathSegment>();
            for (var segment = this; segment is not null; segment = segment._parent)
                segments.Push(segment);
            var path = new StringBuilder();
            foreach (var segment in segments)
            {
                if (segment._property is null)
                    path.Append('[').Append(segment._index.ToString(CultureInfo.InvariantCulture)).Append(']');
                else if (path.Length == 0)
                    path.Append(segment._property);
                else
                    path.Append('.').Append(segment._property);
            }

            return path.ToString();
        }
    }
}
