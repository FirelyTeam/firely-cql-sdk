/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Numerics;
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
    private const int RecentCount = 1024;

    private static readonly ConcurrentDictionary<Type, TypeAnswer> Answers = new();

    /// <summary>
    /// Answers by the hash code of their type, so that the comparison of two identical tuples costs no dictionary lookup.
    /// The first type with a hash code keeps its place, and the others are found in <see cref="Answers"/>.
    /// </summary>
    private static readonly TypeAnswer?[] Recent = new TypeAnswer?[RecentCount];

    /// <summary>The answer for a type that gets no entry. Its type is that of no value.</summary>
    private static readonly TypeAnswer NotCached = new(typeof(void), CanBeUnknown: true);

    /// <summary>
    /// The answer for the type of a value.
    /// </summary>
    public static TypeAnswer Of(object value)
    {
        var type = value.GetType();
        return Recent[RecentIndex(type)] is { } recent && recent.Type == type
            ? recent
            : LookUp(type);
    }

    private static int RecentIndex(Type type) =>
        RuntimeHelpers.GetHashCode(type) & (RecentCount - 1);

    private static TypeAnswer LookUp(Type type)
    {
        var answer = AnswerFor(type);
        if (answer.Type == type)
            Recent[RecentIndex(type)] ??= answer;

        return answer;
    }

    /// <summary>
    /// Whether a value of the type can be one that is not known to equal itself.
    /// </summary>
    public static bool CanBeUnknown(Type type) =>
        AnswerFor(type).CanBeUnknown;

    /// <summary>
    /// The indices in the <see cref="ITuple"/> of the elements that <see cref="CanBeUnknown"/> is true for.
    /// </summary>
    public static int[] TupleElementsToCheck(ITuple tuple) =>
        Of(tuple).TupleElements ?? [.. Enumerable.Range(0, tuple.Length)];

    /// <summary>
    /// The check for the types whose values themselves, rather than the values they hold, can be not known to equal
    /// themselves, or <see langword="null"/> for another type.
    /// </summary>
    private static ValueCheck? ValueCheckFor(Type type)
    {
        if (type == typeof(CqlRatio))
            return new RatioCheck();

        if (!type.IsGenericType)
            return null;

        var definition = type.GetGenericTypeDefinition();
        return definition == typeof(CqlInterval<>) ? create(typeof(IntervalCheck<>))
            : definition == typeof(CqlUncertain<>) ? create(typeof(UncertainCheck<>))
            : null;

        ValueCheck create(Type checkType) =>
            (ValueCheck)Activator.CreateInstance(checkType.MakeGenericType(type.GetGenericArguments()))!;
    }

    /// <param name="type">The type to give the answer for.</param>
    /// <param name="inProgress">
    /// The types being analyzed that led to this one. A type can enumerate itself, directly or through another type; its
    /// values get a look.
    /// </param>
    private static TypeAnswer AnswerFor(Type type, ImmutableStack<Type>? inProgress = null)
    {
        if (Answers.TryGetValue(type, out var answer))
            return answer;

        inProgress ??= [];
        if (inProgress.Contains(type))
            return NotCached;

        // An entry for a collectible type would keep its AssemblyLoadContext loaded. Every value of such a type gets a
        // look instead, which gives the same result.
        if (type.IsCollectible)
            return NotCached;

        return Answers.GetOrAdd(type, Analyze(type, inProgress.Push(type)));
    }

    private static TypeAnswer Analyze(Type type, ImmutableStack<Type> inProgress)
    {
        if (Nullable.GetUnderlyingType(type) is { } underlyingType)
            return AnswerFor(underlyingType, inProgress);

        if (ValueCheckFor(type) is { } check)
            return new(type, CanBeUnknown: true, Check: check);

        if (typeof(ITuple).IsAssignableFrom(type))
        {
            if (!IsValueTuple(type))
                return new(type, CanBeUnknown: true);

            (int Index, Type Type)[] elements = [.. TupleElementTypes(type).Index().Where(e => canBeUnknown(e.Item))];
            var uncertainties = elements.Where(e => IsUncertain(e.Type)).Select(e => e.Index).ToArray();
            return new(type, elements.Length > 0, [.. elements.Select(e => e.Index)])
            {
                AreUncertaintiesCertain = uncertainties.Length > 0 ? CompileAreUncertaintiesCertain(type, uncertainties) : null,
                OtherTupleElements = [.. elements.Where(e => !IsUncertain(e.Type)).Select(e => (e.Index, AnswerFor(e.Type, inProgress).Check))],
            };
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
            return new(type, type.GetGenericArguments().Any(canBeUnknown));

        if (type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type))
        {
            Type[] elementTypes = [.. type.GetInterfaces().Prepend(type).Where(IsGenericEnumerable).Select(i => i.GetGenericArguments()[0])];
            return new(type, elementTypes.Length == 0 || elementTypes.Any(canBeUnknown));
        }

        // A value declared as Any or as a choice can be of every type.
        return new(type, type == typeof(object) || type.IsInterface);

        bool canBeUnknown(Type partType) => AnswerFor(partType, inProgress).CanBeUnknown;
    }

    private static bool IsUncertain(Type type) =>
        (Nullable.GetUnderlyingType(type) ?? type) is { IsGenericType: true } t && t.GetGenericTypeDefinition() == typeof(CqlUncertain<>);

    /// <summary>
    /// Compiles a function that reads the uncertainties from the fields of a tuple, which saves making an object for each,
    /// as the indexer of <see cref="ITuple"/> does.
    /// </summary>
    private static Func<ITuple, bool> CompileAreUncertaintiesCertain(Type tupleType, int[] indices)
    {
        var tuple = Expression.Parameter(typeof(ITuple));
        return Expression.Lambda<Func<ITuple, bool>>(indices.Select(isCertain).Aggregate(Expression.AndAlso), tuple).Compile();

        Expression isCertain(int index)
        {
            Expression rest = Expression.Unbox(tuple, tupleType);
            for (; index >= 7; index -= 7)
                rest = Expression.Field(rest, nameof(ValueTuple<,,,,,,,>.Rest));

            Expression element = Expression.Field(rest, $"Item{index + 1}");
            return Nullable.GetUnderlyingType(element.Type) is null
                ? Expression.Property(element, nameof(CqlUncertain<>.IsCertain))
                : Expression.OrElse(
                    Expression.Not(Expression.Property(element, nameof(Nullable<>.HasValue))),
                    Expression.Property(Expression.Property(element, nameof(Nullable<>.Value)), nameof(CqlUncertain<>.IsCertain)));
        }
    }

    private static bool IsValueTuple(Type type) =>
        type.IsValueType && type.Assembly == typeof(ValueTuple).Assembly;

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

    /// <param name="Type">The type that the answer is for.</param>
    /// <param name="CanBeUnknown">Whether a value of the type can be one that is not known to equal itself.</param>
    /// <param name="TupleElements">
    /// For a tuple type, the indices of the elements that can be such values, or <see langword="null"/> for all of them.
    /// </param>
    /// <param name="Check">Tells of a value of the type whether it is known to equal itself.</param>
    internal sealed record TypeAnswer(Type Type, bool CanBeUnknown, int[]? TupleElements = null, ValueCheck? Check = null)
    {
        /// <summary>
        /// For a tuple type with elements that are a <see cref="CqlUncertain{T}"/>, whether each of them is certain or null.
        /// </summary>
        public Func<ITuple, bool>? AreUncertaintiesCertain { get; init; }

        /// <summary>
        /// The rest of <see cref="TupleElements"/>, each with the check for its type if it has one.
        /// </summary>
        public (int Index, ValueCheck? Check)[]? OtherTupleElements { get; init; }
    }

    /// <summary>
    /// Tells of a value whether it is known to equal itself, without the comparer registered for its type.
    /// </summary>
    internal abstract class ValueCheck
    {
        /// <returns>The answer, or <see langword="null"/> when only the comparer can tell.</returns>
        public abstract bool? IsKnownToEqualItself(object value);
    }

    private sealed class RatioCheck : ValueCheck
    {
        public override bool? IsKnownToEqualItself(object value) =>
            (CqlRatio)value is { numerator: not null, denominator: not null };
    }

    private sealed class IntervalCheck<T> : ValueCheck
    {
        public override bool? IsKnownToEqualItself(object value) =>
            IntervalComparer<T>.HasKnownBoundaries((CqlInterval<T>)value);
    }

    private sealed class UncertainCheck<T> : ValueCheck
        where T : struct, INumber<T>
    {
        public override bool? IsKnownToEqualItself(object value) =>
            ((CqlUncertain<T>)value).IsCertain;
    }
}
