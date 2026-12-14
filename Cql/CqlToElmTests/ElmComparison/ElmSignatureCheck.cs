/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.Json.Nodes;

namespace Hl7.Cql.CqlToElm.Test.ElmComparison;

/// <summary>
/// Checks that the signature of every function call that has one names exactly one definition of the function it calls.
/// The ELM-to-C# compiler converts each argument of a call to the type its signature gives, so a signature naming another
/// overload changes what the generated code calls. The check needs no reference ELM.
/// </summary>
/// <remarks>
/// A call without a signature is not checked. This translator writes none on the model conversions it inserts itself,
/// such as calls to <c>FHIRHelpers.ToString</c>, so those are not covered.
/// </remarks>
internal static class ElmSignatureCheck
{
    /// <summary>
    /// The problems with the signatures of the function calls in a library, in its statements and parameter defaults: a
    /// call whose signature matches no definition, or more than one, of the function it names. A call without a
    /// signature, or into a library that is not in <paramref name="librariesById"/>, is not checked.
    /// </summary>
    /// <param name="library">The normalized library whose calls are checked (see <see cref="ElmNormalizer"/>).</param>
    /// <param name="libraryId">The identifier of <paramref name="library"/>, as <paramref name="librariesById"/> names it.</param>
    /// <param name="librariesById">The normalized libraries of the corpus, by their identifier <c>Name-Version</c>.</param>
    public static IReadOnlyList<string> Problems(JsonObject library, string libraryId, IReadOnlyDictionary<string, JsonObject> librariesById)
    {
        var includes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var include in (library["includes"]?["def"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if ((string?)include["localIdentifier"] is { } alias && (string?)include["path"] is { } name && Resolve(name, (string?)include["version"]) is { } id)
                includes.TryAdd(alias, id);
        }

        var problems = new List<string>();
        foreach (var statement in library["statements"]?["def"] as JsonArray ?? [])
            Walk(statement, $"statements[{ElmNormalizer.DisplayKey(statement)}]");
        foreach (var parameter in library["parameters"]?["def"] as JsonArray ?? [])
            Walk(parameter, $"parameters[{ElmNormalizer.DisplayKey(parameter)}]");
        return problems;

        // The corpus library an include names: by name and version, or, without a version, the one library of that name.
        string? Resolve(string name, string? version)
        {
            if (!string.IsNullOrEmpty(version))
                return $"{name}-{version}";
            var candidates = librariesById.Keys.Where(k => k == name || k.StartsWith(name + "-", StringComparison.Ordinal)).Take(2).ToList();
            return candidates.Count == 1 ? candidates[0] : null;
        }

        void Walk(JsonNode? node, string path)
        {
            switch (node)
            {
                case JsonObject o:
                    if ((string?)o["type"] == "FunctionRef" && o["signature"] is JsonArray { Count: > 0 } signature)
                        CheckCall(o, signature, path);
                    foreach (var (key, value) in o)
                        Walk(value, $"{path}.{key}");
                    break;
                case JsonArray a:
                    for (var i = 0; i < a.Count; i++)
                        Walk(a[i], $"{path}[{i}]");
                    break;
            }
        }

        void CheckCall(JsonObject call, JsonArray signature, string path)
        {
            var name = (string?)call["name"];
            var targetId = (string?)call["libraryName"] is { } alias
                               ? includes.GetValueOrDefault(alias)
                               : libraryId;
            if (name is null || targetId is null || !librariesById.TryGetValue(targetId, out var target))
                return;

            var matches = (target["statements"]?["def"] as JsonArray ?? [])
                .OfType<JsonObject>()
                .Where(d => (string?)d["type"] == "FunctionDef" && (string?)d["name"] == name)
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
}
