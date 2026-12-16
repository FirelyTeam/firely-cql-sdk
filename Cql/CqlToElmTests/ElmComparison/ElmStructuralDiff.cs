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
/// The kind of a structural difference between the ELM this translator emits and the reference ELM.
/// </summary>
internal enum DivergenceKind
{
    /// <summary>
    /// One side wraps an expression in a conversion (such as <c>As</c>, <c>ToDecimal</c> or a <c>FHIRHelpers</c>
    /// conversion function) where the other has the expression itself, or converts it differently.
    /// </summary>
    ConversionPlacement,

    /// <summary>The reference has a node or definition that this translator does not emit.</summary>
    MissingNode,

    /// <summary>This translator emits a node or definition that the reference does not have.</summary>
    ExtraNode,

    /// <summary>The two sides have a different kind of node in the same place.</summary>
    ReplacedNode,

    /// <summary>The two sides have the same node, typed differently.</summary>
    TypeDifference,

    /// <summary>The two sides have the same node with a different attribute value.</summary>
    ValueDifference,
}

/// <summary>
/// One structural difference.
/// </summary>
/// <param name="Kind">The kind of difference.</param>
/// <param name="Path">Where it is: the definition, then the properties leading to the node.</param>
/// <param name="Detail">What differs, this translator's side first.</param>
internal sealed record Divergence(DivergenceKind Kind, string Path, string Detail)
{
    /// <inheritdoc />
    public override string ToString() => $"{Kind}: {Path}: {Detail}";
}

/// <summary>
/// Compares two normalized ELM libraries (see <see cref="ElmNormalizer"/>) and lists where their structure differs.
/// Definitions are matched by <see cref="ElmNormalizer.DefinitionKey"/>, and a function left over by its name and
/// number of operands; all other arrays by position.
/// A node of a different kind is reported once and not descended into, so one difference does not cascade into
/// its subtree. A conversion that only one side has is reported once, and the comparison continues with its operand.
/// </summary>
internal static class ElmStructuralDiff
{
    /// <summary>
    /// The ELM nodes that count as a conversion: the operators of the schema's Type Operators section
    /// (<c>Cql/Elm/Schema/expression.xsd</c>) that take one operand. These are the conversions (<c>As</c>,
    /// <c>Convert</c> and the <c>To</c> operators) and the tests whether a conversion succeeds (<c>CanConvert</c> and
    /// the <c>ConvertsTo</c> operators). <c>ElmStructuralDiffTest</c> checks this list against the schema.
    /// </summary>
    /// <remarks>
    /// Deliberate exceptions: <c>Is</c> is left out, because it tests the type of its operand rather than converting it.
    /// <c>ConvertQuantity</c> and <c>CanConvertQuantity</c> are left out, because they take a second operand, the unit,
    /// so neither wraps a single expression. A call to a <c>FHIRHelpers</c> function whose name starts with <c>To</c>,
    /// a model conversion, also counts as a conversion (see <see cref="IsConversion"/>).
    /// </remarks>
    internal static readonly IReadOnlySet<string> ConversionNodes = new HashSet<string>(StringComparer.Ordinal)
    {
        "As", "Convert", "CanConvert", "ToBoolean", "ToConcept", "ToDate", "ToDateTime", "ToDecimal", "ToInteger", "ToLong",
        "ToQuantity", "ToRatio", "ToList", "ToChars", "ToString", "ToTime", "ConvertsToBoolean", "ConvertsToDate",
        "ConvertsToDateTime", "ConvertsToDecimal", "ConvertsToInteger", "ConvertsToLong", "ConvertsToQuantity",
        "ConvertsToRatio", "ConvertsToString", "ConvertsToTime",
    };

    /// <summary>
    /// The operators of the schema's Type Operators section that take one operand but are not in
    /// <see cref="ConversionNodes"/>, as its remarks explain.
    /// </summary>
    internal static readonly IReadOnlySet<string> UnaryTypeOperatorsThatAreNotConversions = new HashSet<string>(StringComparer.Ordinal) { "Is" };

    /// <summary>
    /// Lists the differences between the normalized <paramref name="actual"/> library, emitted by this translator,
    /// and the normalized <paramref name="reference"/> library.
    /// </summary>
    public static IReadOnlyList<Divergence> Compare(JsonObject actual, JsonObject reference) =>
        CompareByDefinition(actual, reference).Values.SelectMany(divergences => divergences).ToList();

    /// <summary>
    /// The key under which <see cref="CompareByDefinition"/> lists the divergences outside the library's definitions:
    /// its identifier and the other attributes of the library itself.
    /// </summary>
    public const string LibraryKey = "(library)";

    /// <summary>
    /// The prefix of the key of a definition outside the statements, by its section: <c>parameter:Measurement Period</c>.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> SectionPrefixes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["usings"] = "using:", ["includes"] = "include:", ["parameters"] = "parameter:", ["codeSystems"] = "codesystem:",
        ["valueSets"] = "valueset:", ["codes"] = "code:", ["concepts"] = "concept:", ["contexts"] = "context:",
    };

    /// <summary>
    /// Whether a key of <see cref="CompareByDefinition"/> names a statement, rather than another definition or the
    /// library itself.
    /// </summary>
    public static bool IsStatementKey(string key) =>
        key != LibraryKey && !SectionPrefixes.Values.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>
    /// Lists the differences between the normalized <paramref name="actual"/> and <paramref name="reference"/>
    /// libraries per definition. A statement is keyed by its <see cref="ElmNormalizer.DisplayKey"/> on the reference
    /// side, or on this translator's side for a statement the reference does not have; any other definition by that key
    /// after the prefix of its section, such as <c>parameter:Measurement Period</c>. Everything else is listed under
    /// <see cref="LibraryKey"/>. Every definition of either side has an entry, an empty one when it matches.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<Divergence>> CompareByDefinition(JsonObject actual, JsonObject reference)
    {
        var byDefinition = new SortedDictionary<string, List<Divergence>>(StringComparer.Ordinal) { [LibraryKey] = [] };
        foreach (var key in Keys(actual, reference))
        {
            if (ElmNormalizer.DefinitionSections.Contains(key))
            {
                var prefix = SectionPrefixes.GetValueOrDefault(key, "");
                foreach (var (definition, divergences) in CompareDefinitions(key, actual[key]?["def"] as JsonArray, reference[key]?["def"] as JsonArray))
                {
                    if (!byDefinition.TryGetValue(prefix + definition, out var list))
                        byDefinition[prefix + definition] = list = [];
                    list.AddRange(divergences);
                }
            }
            else
            {
                CompareNodes(actual[key], reference[key], key, byDefinition[LibraryKey]);
            }
        }

        return byDefinition.ToDictionary(p => p.Key, p => (IReadOnlyList<Divergence>)p.Value, StringComparer.Ordinal);
    }

    /// <summary>
    /// Pairs the definitions of a section and compares each pair, returning the divergences per definition. A
    /// definition is paired with the one of the same <see cref="ElmNormalizer.DefinitionKey"/> on the other side. A
    /// function left over is then paired with the one function of the same name and number of operands left on the
    /// other side, when there is exactly one on each side: its operand types differ, and it is compared rather than
    /// reported as missing on one side and extra on the other.
    /// </summary>
    private static IEnumerable<(string Definition, List<Divergence> Divergences)> CompareDefinitions(string section, JsonArray? actual, JsonArray? reference)
    {
        var actualByKey = ByKey(section, actual);
        var referenceByKey = ByKey(section, reference);

        var pairs = new List<(JsonNode? Actual, JsonNode? Reference)>();
        foreach (var key in referenceByKey.Keys.Where(actualByKey.ContainsKey).ToList())
        {
            pairs.Add((actualByKey[key], referenceByKey[key]));
            actualByKey.Remove(key);
            referenceByKey.Remove(key);
        }

        foreach (var group in referenceByKey.Values.Where(IsFunction).GroupBy(SignatureShape, StringComparer.Ordinal).ToList())
        {
            var candidates = actualByKey.Where(p => IsFunction(p.Value) && SignatureShape(p.Value) == group.Key).ToList();
            if (group.Count() != 1 || candidates.Count != 1)
                continue;
            pairs.Add((candidates[0].Value, group.Single()));
            actualByKey.Remove(candidates[0].Key);
            referenceByKey.Remove(referenceByKey.Single(p => ReferenceEquals(p.Value, group.Single())).Key);
        }

        pairs.AddRange(referenceByKey.Values.Select(r => ((JsonNode?)null, (JsonNode?)r)));
        pairs.AddRange(actualByKey.Values.Select(a => ((JsonNode?)a, (JsonNode?)null)));

        foreach (var (a, r) in pairs)
        {
            var definition = ElmNormalizer.DisplayKey(r ?? a);
            var path = $"{section}[{definition}]";
            var divergences = new List<Divergence>();
            switch (a, r)
            {
                case (null, { } missing):
                    divergences.Add(new(DivergenceKind.MissingNode, path, $"absent vs {Describe(missing)}"));
                    break;
                case ({ } extra, null):
                    divergences.Add(new(DivergenceKind.ExtraNode, path, $"{Describe(extra)} vs absent"));
                    break;
                case ({ } both, { } other):
                    CompareNodes(both, other, path, divergences);
                    break;
            }
            yield return (definition, divergences);
        }

        static bool IsFunction(JsonNode definition) => (string?)definition["type"] == "FunctionDef";

        static string SignatureShape(JsonNode function) =>
            $"{(string?)function["name"]}/{(function["operand"] as JsonArray)?.Count ?? 0}";
    }

    private static Dictionary<string, JsonNode> ByKey(string section, JsonArray? definitions)
    {
        var byKey = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
        foreach (var definition in definitions ?? [])
        {
            if (definition is null)
                continue;
            var key = ElmNormalizer.DefinitionKey(section, definition);
            // Two definitions with the same key are an error in their library; keep both apart rather than drop one.
            var unique = key;
            for (var i = 2; byKey.ContainsKey(unique); i++)
                unique = $"{key}#{i}";
            byKey.Add(unique, definition);
        }

        return byKey;
    }

    private static void CompareNodes(JsonNode? actual, JsonNode? reference, string path, List<Divergence> divergences)
    {
        switch (actual, reference)
        {
            case (null, null):
                return;
            case (null, JsonObject or JsonArray):
                divergences.Add(new(DivergenceKind.MissingNode, path, $"absent vs {Describe(reference)}"));
                return;
            case (JsonObject or JsonArray, null):
                divergences.Add(new(DivergenceKind.ExtraNode, path, $"{Describe(actual)} vs absent"));
                return;
            case (JsonObject a, JsonObject r):
                CompareObjects(a, r, path, divergences);
                return;
            case (JsonArray a, JsonArray r):
                CompareArrays(a, r, path, divergences);
                return;
            default:
                if (!JsonNode.DeepEquals(actual, reference))
                    divergences.Add(new(DivergenceKind.ValueDifference, path, $"{Value(actual)} vs {Value(reference)}"));
                return;
        }
    }

    private static void CompareObjects(JsonObject actual, JsonObject reference, string path, List<Divergence> divergences)
    {
        var actualType = NodeType(actual);
        var referenceType = NodeType(reference);
        if (!SameKind(actual, reference))
        {
            // A conversion on one side only, around a node of the other side's kind: ToDecimal(x) against x,
            // FHIRHelpers.ToConcept(Common.F(x)) against Common.F(x), or As(As(x)) against As(x). Report it, then
            // compare what it converts with the other side.
            if (IsConversion(actual) && Operand(actual) is { } actualOperand && SameKind(actualOperand, reference))
            {
                divergences.Add(new(DivergenceKind.ConversionPlacement, path, $"{Describe(actual)} vs none"));
                CompareNodes(actualOperand, reference, path, divergences);
                return;
            }

            if (IsConversion(reference) && Operand(reference) is { } referenceOperand && SameKind(actual, referenceOperand))
            {
                divergences.Add(new(DivergenceKind.ConversionPlacement, path, $"none vs {Describe(reference)}"));
                CompareNodes(actual, referenceOperand, path, divergences);
                return;
            }

            // Two different conversions of the same operand: As(x) against ToDecimal(x), ToDecimal(x) against
            // FHIRHelpers.ToDecimal(x), or FHIRHelpers.ToDate(x) against FHIRHelpers.ToDateTime(x). Two conversions of
            // the same node type other than a function call, such as As(x) to different types, are compared by their
            // properties instead, so that the type they convert to is a type difference.
            if (IsConversion(actual) && IsConversion(reference)
                && (actualType != referenceType || actualType == "FunctionRef")
                && Operand(actual) is { } a && Operand(reference) is { } r)
            {
                divergences.Add(new(DivergenceKind.ConversionPlacement, path, $"{Describe(actual)} vs {Describe(reference)}"));
                CompareNodes(a, r, path, divergences);
                return;
            }

            // A conversion on one side only, around another conversion, As(ToDecimal(x)) against x, or around a node of
            // the other side's type that differs from it, ToDecimal(Common.F(x)) against Common.G(x).
            if (actualType != referenceType)
            {
                if (IsConversion(actual) && Operand(actual) is { } convertedActual
                    && (IsConversion(convertedActual) || (NodeType(convertedActual) == referenceType && !IsConversion(reference))))
                {
                    divergences.Add(new(DivergenceKind.ConversionPlacement, path, $"{Describe(actual)} vs none"));
                    CompareNodes(convertedActual, reference, path, divergences);
                    return;
                }

                if (IsConversion(reference) && Operand(reference) is { } convertedReference
                    && (IsConversion(convertedReference) || (NodeType(convertedReference) == actualType && !IsConversion(actual))))
                {
                    divergences.Add(new(DivergenceKind.ConversionPlacement, path, $"none vs {Describe(reference)}"));
                    CompareNodes(actual, convertedReference, path, divergences);
                    return;
                }
            }
        }

        if (actualType != referenceType)
        {
            divergences.Add(new(DivergenceKind.ReplacedNode, path, $"{Describe(actual)} vs {Describe(reference)}"));
            return;
        }

        foreach (var key in Keys(actual, reference))
        {
            if (key == "type")
                continue;
            var childPath = $"{path}.{key}";
            if (key == "signature")
            {
                // The signature gives the types the arguments of a call are converted to, and so which overload is called.
                // It is compared where both sides write one, and a function call without one where the reference writes
                // one is a difference. A signature on this translator's side only is not: the reference writes none on
                // the model conversions it inserts. A call that already names another function or library is reported
                // there, so its signature is not compared as well. The reference also writes signatures on operators,
                // which this translator does not; only those of function calls are compared.
                var sameFunction = JsonNode.DeepEquals(actual["name"], reference["name"]) && JsonNode.DeepEquals(actual["libraryName"], reference["libraryName"]);
                if (sameFunction && actual[key] is { } actualSignature && reference[key] is { } referenceSignature && !JsonNode.DeepEquals(actualSignature, referenceSignature))
                    divergences.Add(new(DivergenceKind.TypeDifference, childPath, $"{SignatureText(actualSignature)} vs {SignatureText(referenceSignature)}"));
                else if (sameFunction && actualType == "FunctionRef" && actual[key] is null && reference[key] is JsonArray { Count: > 0 } onlyReferenceSignature)
                    divergences.Add(new(DivergenceKind.TypeDifference, childPath, $"absent vs {SignatureText(onlyReferenceSignature)}"));
                continue;
            }
            if (IsTypeProperty(key))
            {
                var at = actual[key];
                var rt = reference[key];
                // A result type present on one side only is a difference in what the translators annotate, not in
                // the type. Any other type, such as the one an As converts to, is part of what the node means.
                if (key == "resultTypeSpecifier" && (at is null || rt is null))
                    continue;
                if (!JsonNode.DeepEquals(at, rt))
                    divergences.Add(new(DivergenceKind.TypeDifference, childPath, $"{TypeText(at)} vs {TypeText(rt)}"));
                continue;
            }

            CompareNodes(actual[key], reference[key], childPath, divergences);
        }
    }

    private static void CompareArrays(JsonArray actual, JsonArray reference, string path, List<Divergence> divergences)
    {
        var common = Math.Min(actual.Count, reference.Count);
        for (var i = 0; i < common; i++)
            CompareNodes(actual[i], reference[i], $"{path}[{i}]", divergences);
        for (var i = common; i < actual.Count; i++)
            divergences.Add(new(DivergenceKind.ExtraNode, $"{path}[{i}]", $"{Describe(actual[i])} vs absent"));
        for (var i = common; i < reference.Count; i++)
            divergences.Add(new(DivergenceKind.MissingNode, $"{path}[{i}]", $"absent vs {Describe(reference[i])}"));
    }

    /// <summary>
    /// The attributes that name a type by its qualified name and have no type specifier spelling: the type of a
    /// literal, of an instance, of a retrieve and of an included related retrieve.
    /// </summary>
    private static readonly HashSet<string> TypeNameProperties = new(StringComparer.Ordinal)
    {
        "valueType", "classType", "dataType", "relatedDataType",
    };

    /// <summary>
    /// Whether the property holds a type: a result type, the type an operation converts to, tests or declares, or
    /// the type a literal, instance or retrieve has.
    /// </summary>
    private static bool IsTypeProperty(string key) =>
        key.EndsWith("TypeSpecifier", StringComparison.Ordinal) || TypeNameProperties.Contains(key);

    private static bool IsConversion(JsonObject node)
    {
        var type = NodeType(node);
        if (type is not null && ConversionNodes.Contains(type))
            return true;
        // Model conversions are calls to FHIRHelpers functions such as ToString, ToDateTime and ToInterval.
        return type == "FunctionRef"
               && (string?)node["libraryName"] == "FHIRHelpers"
               && ((string?)node["name"])?.StartsWith("To", StringComparison.Ordinal) == true
               && node["operand"] is JsonArray { Count: 1 };
    }

    /// <summary>
    /// What identifies a conversion: its node type, the function it calls and the type it converts to.
    /// </summary>
    private static string ConversionKey(JsonObject conversion) =>
        $"{NodeType(conversion)}|{(string?)conversion["libraryName"]}|{(string?)conversion["name"]}|"
        + $"{conversion["asTypeSpecifier"]?.ToJsonString()}|{conversion["toTypeSpecifier"]?.ToJsonString()}";

    private static bool SameConversion(JsonObject a, JsonObject b) =>
        IsConversion(a) && IsConversion(b) && ConversionKey(a) == ConversionKey(b);

    /// <summary>
    /// Whether two nodes are the same kind of node: the same conversion, or the same function, or otherwise the
    /// same node type.
    /// </summary>
    private static bool SameKind(JsonObject a, JsonObject b)
    {
        if (NodeType(a) != NodeType(b))
            return false;
        if (IsConversion(a) || IsConversion(b))
            return SameConversion(a, b);
        return NodeType(a) != "FunctionRef"
               || ((string?)a["libraryName"] == (string?)b["libraryName"] && (string?)a["name"] == (string?)b["name"]);
    }

    private static JsonObject? Operand(JsonObject conversion) =>
        conversion["operand"] switch
        {
            JsonObject o                => o,
            JsonArray { Count: 1 } list => list[0] as JsonObject,
            _                           => null,
        };

    private static string? NodeType(JsonObject node) => ElmNormalizer.TypeName(node);

    private static IEnumerable<string> Keys(JsonObject actual, JsonObject reference) =>
        actual.Select(p => p.Key).Union(reference.Select(p => p.Key)).OrderBy(k => k, StringComparer.Ordinal);

    private static string Describe(JsonNode? node) =>
        node switch
        {
            JsonObject o when NodeType(o) is { } type && (string?)o["name"] is { } name => $"{type} {name}",
            JsonObject o when NodeType(o) is { } type                                   => type,
            JsonObject                                                                  => "object",
            JsonArray a                                                                 => $"array of {a.Count}",
            _                                                                           => Value(node),
        };

    private static string SignatureText(JsonNode signature) =>
        $"({string.Join(", ", (signature as JsonArray ?? []).Select(TypeText))})";

    private static string TypeText(JsonNode? node) =>
        node switch
        {
            null => "absent",
            JsonValue v when v.TryGetValue<string>(out var qualifiedName) => ShortName(qualifiedName),
            JsonObject o when NodeType(o) == "NamedTypeSpecifier" => ShortName((string?)o["name"]),
            JsonObject o when NodeType(o) == "ListTypeSpecifier"  => $"List<{TypeText(o["elementType"])}>",
            JsonObject o when NodeType(o) == "IntervalTypeSpecifier" => $"Interval<{TypeText(o["pointType"])}>",
            JsonObject o when NodeType(o) == "ChoiceTypeSpecifier" =>
                $"Choice<{string.Join(", ", (o["choice"] as JsonArray ?? []).Select(TypeText))}>",
            JsonObject o when NodeType(o) == "TupleTypeSpecifier" =>
                $"Tuple{{{string.Join(", ", (o["element"] as JsonArray ?? []).Select(e => $"{(string?)e?["name"]} {TypeText(e?["elementType"])}"))}}}",
            _ => node.ToJsonString(),
        };

    /// <summary>
    /// A qualified type name as <c>Integer</c> for a System type, and as the last segment of its model namespace
    /// and its name otherwise (<c>fhir.Encounter</c>, <c>qicore.Encounter</c>), so types of the same name in different
    /// models stay apart.
    /// </summary>
    private static string ShortName(string? qualifiedName)
    {
        if (qualifiedName is null)
            return "?";
        var close = qualifiedName.LastIndexOf('}');
        if (close < 2 || !qualifiedName.StartsWith('{'))
            return qualifiedName;
        var name = qualifiedName[(close + 1)..];
        if (qualifiedName.StartsWith("{urn:hl7-org:elm-types:r1}", StringComparison.Ordinal))
            return name;
        var model = qualifiedName[1..close].TrimEnd('/');
        return $"{model[(model.LastIndexOfAny(['/', ':']) + 1)..]}.{name}";
    }

    private static string Value(JsonNode? node)
    {
        var text = node?.ToJsonString() ?? "absent";
        return text.Length > 80 ? text[..80] + "…" : text;
    }
}
