/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;
using Hl7.Cql.Elm.Serialization;

namespace Hl7.Cql.Compiler;

/// <summary>
/// What differs between two functions of a library with the same name and operand types.
/// </summary>
internal enum OverloadDifference
{
    Body,
    AccessLevel,
    Context,
    Fluent,
    External,
    ResultType,
}

/// <summary>
/// Compares two functions of a library that have the same name and operand types, which a call cannot tell apart.
/// </summary>
/// <remarks>
/// <para>
/// The bodies are compared as ELM, ignoring <c>localId</c>, <c>locator</c> and <c>annotation</c> (the annotations hold
/// the CQL source text, which names the profile), and with the second function's operand references renamed, by
/// position, to the first function's operand names. How the operands are typed is not compared: the operand types are
/// the same, or the two would not have the same signature.
/// </para>
/// <para>
/// Access level, context, fluentness, being external and the result type are compared as well.
/// </para>
/// </remarks>
internal static class SameSignatureFunctions
{
    private static readonly JsonSerializerOptions SerializerOptions = LibraryJsonSerializer.BuildSerializerOptions();
    private static readonly string[] IgnoredProperties = ["localId", "locator", "annotation"];
    private static readonly IReadOnlyDictionary<string, string> NoRenames = new Dictionary<string, string>();

    /// <summary>
    /// Returns what differs between <paramref name="first"/> and <paramref name="second"/>, or <see langword="null"/>
    /// when the second is a copy of the first that can be dropped.
    /// </summary>
    public static OverloadDifference? FindDifference(FunctionDef first, FunctionDef second)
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
