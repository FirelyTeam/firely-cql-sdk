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
/// Two shapes of ELM that mean the same, and that this translator and the reference do not always choose alike. Its
/// <see cref="Rewrite"/> turns one shape into the other; it is applied to both sides, so that the two compare as
/// equal whichever shape each chose.
/// </summary>
/// <param name="Name">The name of the difference, as the README lists it.</param>
/// <param name="Rewrite">Returns the other shape for a node in the rewritten shape, or <see langword="null"/> for a
/// node the difference does not apply to. Nodes are rewritten bottom-up, so the children of a node are already
/// rewritten.</param>
internal sealed record KnownDifference(string Name, Func<JsonObject, JsonNode?> Rewrite);

/// <summary>
/// The known differences between this translator's ELM and the reference ELM: shapes that differ but mean the same.
/// Each has a unit test in <c>KnownDifferencesTest</c> that shows both shapes, and an entry in
/// <c>ElmComparison/README.md</c>. A difference that is not listed here is a real difference.
/// </summary>
internal static class KnownDifferences
{
    /// <summary>
    /// A cast of a value to a type that it already has, to a choice type that includes its type, or to
    /// <c>System.Any</c>, for example of an argument to the wider choice type of a function's operand. Such a cast
    /// always succeeds and leaves the value as it is, so it is removed. Either translator writes it in some places and
    /// not in others.
    /// </summary>
    public static KnownDifference WideningAs { get; } = new(nameof(WideningAs), node =>
    {
        if (ElmNormalizer.TypeName(node) != "As" || node["strict"] is JsonValue strict && strict.GetValue<bool>())
            return null;
        if (node["operand"] is not JsonObject operand || node["asTypeSpecifier"] is not JsonObject target)
            return null;
        // A cast without a result type, as the reference translator writes the casts it inserts, has the type it casts to.
        var source = operand["resultTypeSpecifier"] as JsonObject
                     ?? (ElmNormalizer.TypeName(operand) == "As" ? operand["asTypeSpecifier"] as JsonObject : null);
        if (source is null)
            return null;
        var widens = (string?)target["name"] == "{urn:hl7-org:elm-types:r1}Any" && (string?)target["type"] == "NamedTypeSpecifier"
                     || Alternatives(target).IsSupersetOf(Alternatives(source));
        return widens ? operand.DeepClone() : null;

        // A choice type as the set of its alternatives, any other type as a set of one.
        static HashSet<string> Alternatives(JsonObject type) =>
            (string?)type["type"] == "ChoiceTypeSpecifier" && type["choice"] is JsonArray choice
                ? choice.Select(c => c?.ToJsonString() ?? "").ToHashSet(StringComparer.Ordinal)
                : [type.ToJsonString()];
    });

    /// <summary>
    /// All known differences, in the order they are applied to a node.
    /// </summary>
    public static IReadOnlyList<KnownDifference> All { get; } = [WideningAs];

    /// <summary>
    /// Returns a copy of a normalized library in which every known difference is rewritten into one shape. It is
    /// applied to both the library of this translator and the reference library.
    /// </summary>
    /// <param name="normalizedLibrary">The normalized library to rewrite.</param>
    /// <param name="differences">The known differences to apply; <see cref="All"/> when <see langword="null"/>.</param>
    /// <param name="rewrites">When given, receives the number of nodes each known difference rewrote, by its
    /// <see cref="KnownDifference.Name"/>, added to what it already holds.</param>
    public static JsonObject Apply(JsonObject normalizedLibrary, IReadOnlyList<KnownDifference>? differences = null, IDictionary<string, int>? rewrites = null) =>
        (JsonObject)Rewrite(normalizedLibrary, differences ?? All, rewrites)!;

    private static JsonNode? Rewrite(JsonNode? node, IReadOnlyList<KnownDifference> differences, IDictionary<string, int>? rewrites)
    {
        switch (node)
        {
            case JsonObject o:
                var rewritten = new JsonObject();
                foreach (var (key, value) in o)
                    rewritten[key] = Rewrite(value, differences, rewrites);
                JsonNode result = rewritten;
                foreach (var difference in differences)
                {
                    if (result is JsonObject current && difference.Rewrite(current) is { } replacement)
                    {
                        result = replacement;
                        if (rewrites is not null)
                            rewrites[difference.Name] = rewrites.TryGetValue(difference.Name, out var count) ? count + 1 : 1;
                    }
                }
                return result;
            case JsonArray a:
                return new JsonArray(a.Select(item => Rewrite(item, differences, rewrites)).ToArray());
            default:
                return node?.DeepClone();
        }
    }
}
