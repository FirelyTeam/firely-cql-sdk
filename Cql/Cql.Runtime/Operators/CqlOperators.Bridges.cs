/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Comparers;

namespace Hl7.Cql.Operators;

partial class CqlOperators
{
    /// <summary>
    /// The order the sort operators use: that of <see cref="SortComparison"/>, and where it has none, that of two
    /// uncertainties by the lowest value they can have and then by the highest. Any other two values count as equal, so
    /// a sort keeps the order they have in its source.
    /// </summary>
    /// <remarks>
    /// A sort needs an answer for every pair, and the opposite answer for the same pair the other way round; the sort of
    /// .NET can throw when it gets anything else.
    /// </remarks>
    private readonly struct ComparerBridge(CqlOperators owningCqlOperators)
        : IComparer<object>, IComparer
    {
        public int Compare(object? x, object? y) =>
            (x, y) is (null, null) // #REVIEW: This is overriding the spec which says that nulls are not equal
                ? 0
                : ReferenceEquals(x, y)
                    ? 0
                    : owningCqlOperators.SortComparison(x, y)
                        ?? UncertainComparison.CompareRanges(x!, y!)
                        ?? 0;
    }

    private readonly struct EqualityComparerBridge(
        CqlOperators owningCqlOperators,
        bool coalesceEqualTo = false)
        : IEqualityComparer<object>, IEqualityComparer
    {
        public new bool Equals(object? x, object? y) =>
            (x, y) is (null,null) // #REVIEW: This is overriding the spec which says that nulls are not equal
            || (ReferenceEquals(x, y) && IsKnownToEqualItself(x!))
            || (owningCqlOperators.Comparer.Equals(x, y, null) ?? coalesceEqualTo);

        private bool IsKnownToEqualItself(object value) =>
            owningCqlOperators.Comparer is not ITypedCqlComparer comparer || comparer.IsKnownToEqualItself(value);

        public int GetHashCode(object obj) =>
            owningCqlOperators.Comparer.GetHashCode(obj);
    }
}
