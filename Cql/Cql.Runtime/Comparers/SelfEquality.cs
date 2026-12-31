/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Primitives;

namespace Hl7.Cql.Comparers;

/// <summary>
/// Tells by type which values need a look before they can be called equal to themselves, so that a comparer of lists or
/// tuples skips the elements for which the answer is always yes.
/// </summary>
/// <remarks>
/// The answers depend on the type alone, so all comparers share them. The value itself is asked with
/// <see cref="CqlComparer{T}.IsKnownToEqualItself"/>.
/// </remarks>
internal static class SelfEquality
{
    private static readonly ConcurrentDictionary<Type, TypeAnswer> Answers = new();

    /// <summary>
    /// Whether a value of the type can be one that is not known to equal itself.
    /// </summary>
    public static bool CanBeUnknown(Type type) =>
        AnswerFor(type).CanBeUnknown;

    /// <summary>
    /// The indices in the <see cref="ITuple"/> of the elements that <see cref="CanBeUnknown"/> is true for.
    /// </summary>
    public static int[] TupleElementsToCheck(ITuple tuple)
    {
        var type = tuple.GetType();
        return AnswerFor(type).TupleElements ?? [.. Enumerable.Range(0, tuple.Length)];
    }

    /// <summary>
    /// The types whose values themselves, rather than the values they hold, can be not known to equal themselves.
    /// </summary>
    private static bool IsUnknownByItself(Type type) =>
        type == typeof(CqlRatio)
        || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(CqlInterval<>))
        || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(CqlUncertain<>));

    private static TypeAnswer AnswerFor(Type type)
    {
        if (Answers.TryGetValue(type, out var answer))
            return answer;

        // An entry for a collectible type would keep its AssemblyLoadContext loaded. Every value of such a type gets a
        // look instead, which gives the same result.
        if (type.IsCollectible)
            return new(CanBeUnknown: true, TupleElements: null);

        return Answers.GetOrAdd(type, Analyze(type));
    }

    private static TypeAnswer Analyze(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } underlyingType)
            return AnswerFor(underlyingType);

        if (IsUnknownByItself(type))
            return new(true);

        if (type.IsValueType && typeof(ITuple).IsAssignableFrom(type))
        {
            int[] elements = [.. TupleElementTypes(type).Index().Where(e => CanBeUnknown(e.Item)).Select(e => e.Index)];
            return new(elements.Length > 0, elements);
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
            return new(type.GetGenericArguments().Any(CanBeUnknown));

        if (type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type))
        {
            Type[] elementTypes = [.. type.GetInterfaces().Prepend(type).Where(IsGenericEnumerable).Select(i => i.GetGenericArguments()[0])];
            return new(elementTypes.Length == 0 || elementTypes.Any(elementType => elementType == type || CanBeUnknown(elementType)));
        }

        // A value declared as Any or as a choice can be of every type.
        return new(type == typeof(object) || type.IsInterface);
    }

    private static bool IsGenericEnumerable(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>);

    // The eighth type argument of a ValueTuple is a tuple of the elements from the eighth on.
    private static IEnumerable<Type> TupleElementTypes(Type tupleType)
    {
        var arguments = tupleType.GetGenericArguments();
        return arguments.Length < 8
            ? arguments
            : arguments.Take(7).Concat(TupleElementTypes(arguments[7]));
    }

    /// <param name="CanBeUnknown">Whether a value of the type can be one that is not known to equal itself.</param>
    /// <param name="TupleElements">
    /// For a tuple type, the indices of the elements that can be such values, or <see langword="null"/> for all of them.
    /// </param>
    private readonly record struct TypeAnswer(bool CanBeUnknown, int[]? TupleElements = null);
}
