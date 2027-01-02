/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;

namespace Hl7.Cql.Comparers;

partial class CqlComparers : CqlComparer<object>, IQuickHashCodeProvider
{
    private ImmutableList<(string Name, Func<Type, Type, bool> ShouldSwap)> _shouldTypeSwapPredicates =
    [
        // Any type in the System namespace is considered less than any type not in the System namespace.
        ("SystemTypesLowestPriority", (xType, yType) => xType.Namespace == "System" && yType.Namespace != "System"),
    ];

    internal CqlComparers ConfigureTypeSwapPredicates(
        Mutator<ImmutableList<(string Name, Func<Type, Type, bool> ShouldSwap)>> configure)
    {
        ThrowIfRegistrationClosed();
        _shouldTypeSwapPredicates = configure(_shouldTypeSwapPredicates);
        return this;
    }

    /// <summary>
    /// Equality is decided by the comparer registered for the values' type, since a type's own
    /// equality may consider two values equal whose CQL equality is indeterminate.
    /// </summary>
    protected override bool DefaultEqualityImpliesEquality => false;

    /// <summary>
    /// Equivalence is decided by the comparer registered for the values' type, since a type's own
    /// equality may consider two values equal that are not equivalent in CQL. A value of a type with
    /// no registered comparer is still equivalent to a value its own equality considers equal.
    /// </summary>
    protected override bool DefaultEqualityImpliesEquivalence => false;

    /// <summary>
    /// The comparer registered for the value's type knows. A value of a type with no registered comparer equals a value
    /// that its own equality considers equal.
    /// </summary>
    public override bool IsKnownToEqualItself(object value) =>
        SelfEquality.Of(value).Check?.IsKnownToEqualItself(value)
        ?? IsKnownToItsComparerToEqualItself(value);

    private bool IsKnownToItsComparerToEqualItself(object value) =>
        SelectComparer(value, GetKeyTypeForComparers(value)) is not ITypedCqlComparer comparer || comparer.IsKnownToEqualItself(value);

    protected override int? CompareValues(
        object x,
        object y,
        string? precision) =>
        CompareWithComparerForTypes(x, y, precision, out _);

    /// <summary>
    /// Compares two members of values that are made up of other values -- the elements of two lists
    /// or tuples, the keys or values of two key-value pairs -- for the comparers of those values,
    /// whose comparison decides their equality.
    /// </summary>
    /// <remarks>
    /// Two members that are known to be unequal but have no order, values of different types, make
    /// the values they belong to unequal. <see cref="ICqlComparer.Compare"/> gives such a pair null,
    /// which would leave the equality of those values unknown instead, so here the pair compares as
    /// 1, as two lists of different lengths do: an inequality, not an order, since CQL orders
    /// neither lists nor tuples. That the pair is of different types comes from the dispatch that
    /// compares it, so each member is compared once, however deeply the values nest.
    /// </remarks>
    internal int? CompareMembers(
        object? x,
        object? y,
        string? precision)
    {
        if (x is null || y is null)
            return Compare(x, y, precision);

        var order = CompareWithComparerForTypes(x, y, precision, out var comparable);
        return comparable ? order : 1;
    }

    /// <summary>
    /// Compares two values with the comparer for their types, after <see cref="ShouldSwapTypes"/>
    /// has chosen which of the two types goes on the left.
    /// </summary>
    /// <param name="x">The first value.</param>
    /// <param name="y">The second value.</param>
    /// <param name="precision">The precision to compare the values to.</param>
    /// <param name="comparable">
    /// Whether that comparer compares the two values. A pair it does not compare, of which a value is
    /// of another type, has no order, and its values are known to be unequal.
    /// </param>
    /// <returns>The comparison of <paramref name="x"/> with <paramref name="y"/>.</returns>
    private int? CompareWithComparerForTypes(
        object x,
        object y,
        string? precision,
        out bool comparable)
    {
        if (TryCompareDirectly(x, y, precision, out var directOrder))
        {
            comparable = true;
            return directOrder;
        }

        bool xySwapped = false;
        var xType = GetKeyTypeForComparers(x);
        {
            var yType = GetKeyTypeForComparers(y);
            if (xType != yType)
            {
                if (ShouldSwapTypes(xType, yType))
                {
                    xySwapped = true;
                    (x, y) = (y, x);
                    xType = yType; // yType won't be used again
                }
            }
        }

        var comparer = SelectComparer(x, xType)
                       ?? throw new ArgumentException($"Cannot compare type {xType.Name}");

        comparable = comparer is not ITypedCqlComparer typedComparer || typedComparer.CanCompare(x, y);
        if (!comparable)
            return null;

        var result = comparer.Compare(x, y, precision);
        return xySwapped ? -result : result;
    }

    private ICqlComparer? SelectComparer(object x, Type xType)
    {
        if (Comparers.TryGetValue(xType, out var c)) return c;

        var comparer = SelectComparerUncached(x, xType);

        // Memoize a comparer resolved via the BaseType walk (below) onto the originally-queried
        // type, so later comparisons of this exact type hit the dictionary directly instead of
        // re-walking the inheritance chain every time. A collectible type is left out: this
        // instance can outlive the AssemblyLoadContext of the type, and an entry would keep that
        // context loaded.
        if (comparer is not null && !xType.IsCollectible)
            Comparers.TryAdd(xType, comparer);

        return comparer;
    }

    private ICqlComparer? SelectComparerUncached(object x, Type xType)
    {
        ICqlComparer? comparer = null;

        if (xType.IsGenericType)
        {
            var gtd = xType.GetGenericTypeDefinition();
            if (ComparerFactories.TryGetValue(gtd, out var factory))
            {
                comparer = factory(xType, this);
            }
            else if (x is IEnumerable && Comparers.TryGetValue(typeof(IEnumerable), out ICqlComparer? enumerableComparer))
            {
                comparer = enumerableComparer;
            }
        }
        else if (x is IEnumerable && Comparers.TryGetValue(typeof(IEnumerable), out ICqlComparer? listComparer))
        {
            comparer = listComparer;
        }

        if (comparer is null && xType.BaseType is not null)
            comparer = SelectComparer(x, xType.BaseType);

        return comparer;
    }

    private bool ShouldSwapTypes(Type xType, Type yType)
    {
        Debug.Assert(xType != yType, "xType and yType must not be the same.");
        foreach (var p in _shouldTypeSwapPredicates)
        {
            if (p.ShouldSwap(xType, yType))
                return true;
        }
        return false;
    }

    protected override bool EquivalentValues(
        object x,
        object y,
        string? precision)
    {
        if (TryEquivalentDirectly(x, y, precision, out var directEquivalent))
            return directEquivalent;

        var xType = GetKeyTypeForComparers(x);
        {
            var yType = GetKeyTypeForComparers(y);
            if (xType != yType)
            {
                if (ShouldSwapTypes(xType, yType))
                {
                    (x, y) = (y, x);
                    xType = yType; // yType won't be used again
                }
            }
        }

        // The same resolution Compare uses, so a type registered only through its base type is
        // equivalent through that registration exactly as it is equal through it.
        var comparer = SelectComparer(x, xType);

        if (comparer != null)
            return comparer.Equivalent(x, y, precision);

        if (EqualityComparer<object>.Default.Equals(x, y))
            return true;

        throw new ArgumentException($"Cannot check equivalence for type {xType.Name}");
    }

    /// <summary>
    /// Two values are equal when the comparer that <see cref="CompareValues"/> uses compares them as
    /// 0. A pair that comparer does not compare, of which a value is of another type, has no order,
    /// but its values are known to be unequal.
    /// </summary>
    protected override bool? EqualsValues(
        object x,
        object y,
        string? precision)
    {
        var order = CompareWithComparerForTypes(x, y, precision, out var comparable);
        return comparable ? CqlComparisonToEquals(order) : false;
    }

    protected override int GetHashCodeValue(object value)
    {
        var xType = GetKeyTypeForComparers(value);

        // Always resolve through SelectComparer -- the exact same resolution Compare/Equals/
        // Equivalent use (direct registration, generic-factory registrations like KeyValuePair<,>,
        // and the BaseType walk), memoized the same way. Deliberately NOT special-cased with a
        // direct Comparers.TryGetValue check here first: SelectComparer's Compare-path memoization
        // can populate Comparers[xType] with ListEqualComparer for any IEnumerable type (e.g.
        // List<int>) the first time it's merely Compared/Equals-checked, before it's ever hashed --
        // a direct-hit fast path here would then serve that memoized entry for GetHashCode too,
        // which only works correctly if the resolved comparer's own GetHashCodeValue is consistent
        // with its Equals (true for ListEqualComparer, which computes a structural hash -- but this
        // single, unconditional call site is what guarantees that invariant instead of relying on
        // callers to special-case IEnumerable before it can be poisoned by memoization).
        if (SelectComparer(value, xType) is { } resolvedComparer)
        {
            return resolvedComparer.GetHashCode(value);
        }

        throw new ArgumentException($"Cannot generate a hash code for {xType.Name}", nameof(value));
    }

    /// <summary>
    /// Gets the quick hash code that the comparer for the type of <paramref name="value"/> gives it, or the full
    /// hash code when that comparer has no quick one.
    /// </summary>
    public int GetQuickHashCode(object value, out bool isFull)
    {
        var comparer = SelectComparer(value, GetKeyTypeForComparers(value));
        if (comparer is IQuickHashCodeProvider provider)
            return provider.GetQuickHashCode(value, out isFull);

        isFull = true;
        return comparer is null ? GetHashCode(value) : comparer.GetHashCode(value);
    }
}