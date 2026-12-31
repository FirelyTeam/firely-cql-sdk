/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Compiler;

/// <summary>
/// Caches <see cref="ICqlOperators"/>' methods by name and by (name, parameter count), so
/// overload resolution doesn't re-reflect on every bind. The methods without an uncertain
/// parameter are also kept apart, as the only candidates for arguments that are no uncertainty.
/// </summary>
internal class CqlOperatorsMethodsCache
{
    private readonly Dictionary<(string methodName, int? parameterCount), List<MethodInfo>> _methods = new();
    private readonly Dictionary<(string methodName, int parameterCount), List<MethodInfo>> _methodsOverPlainValues = new();

    public CqlOperatorsMethodsCache()
    {
        foreach (var methodInfo in typeof(ICqlOperators)
                     .GetMethods(BindingFlags.Instance | BindingFlags.Public)
                     .OrderBy(m => m.Name)
                     .ThenBy(m => m.GetParameters().Length))
        {
            var methodName = methodInfo.Name;
            var parameters = methodInfo.GetParameters();
            var parameterCount = parameters.Length;
            _methods.GetOrAdd((methodName, parameterCount), _ => new()).Add(methodInfo);
            _methods.GetOrAdd((methodName, null), _ => new()).Add(methodInfo);
            if (!parameters.Any(p => IsOrContainsUncertainty(p.ParameterType)))
                _methodsOverPlainValues.GetOrAdd((methodName, parameterCount), _ => new()).Add(methodInfo);
        }
    }

    public IReadOnlyCollection<MethodInfo> GetMethodsByName(string methodName) =>
        _methods.TryGetValue((methodName, null), out var methods)
            ? methods
            : [];

    public IReadOnlyCollection<MethodInfo> GetMethodsByNameAndParamCount(
        string methodName,
        int paramCount) =>
        _methods.TryGetValue((methodName, paramCount), out var methods)
            ? methods
            : [];

    /// <summary>
    /// The candidates of overload resolution for <paramref name="arguments"/>. A method with an uncertain parameter is
    /// one only when an argument is an uncertainty: a null fits any nullable parameter, and an Integer stands for an
    /// uncertainty too, so such a method would otherwise compete for arguments that are no uncertainty.
    /// </summary>
    public IReadOnlyCollection<MethodInfo> GetCandidates(
        string methodName,
        CodeExpression[] arguments) =>
        arguments.Any(a => IsOrContainsUncertainty(a.Type)) ? GetMethodsByNameAndParamCount(methodName, arguments.Length)
        : _methodsOverPlainValues.TryGetValue((methodName, arguments.Length), out var methods) ? methods
        : [];

    // Whether the type is an uncertainty, or a generic type over one, such as a list of them.
    private static bool IsOrContainsUncertainty(Type type) =>
        type.IsGenericType
        && (type.GetGenericTypeDefinition() == typeof(CqlUncertain<>) || type.GetGenericArguments().Any(IsOrContainsUncertainty));
}
