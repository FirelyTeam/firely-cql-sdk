/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Comparers;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Operators;

partial class CqlOperators
{
    /// <summary>
    /// The order the sort operators use: that of the CQL comparison, and where it is unknown, that of
    /// <see cref="UnknownOrder"/>.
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
                    : owningCqlOperators.Comparer.Compare(x, y, null) ?? UnknownOrder(x!, y!);

        /// <summary>
        /// The order of two values whose CQL comparison is unknown.
        /// </summary>
        /// <remarks>
        /// Two dates or times whose comparison is unknown agree as far as both go, so the one that leaves components out
        /// comes first: a component that is not there orders as a null does, which is "considered lower than any
        /// non-null value" (CQL 1.5.3, Author's Guide, "Sorting"). Two uncertainties order by the lowest value they can
        /// have, and then by the highest. Any other two values count as equal, so a sort keeps the order they have in
        /// its source.
        /// </remarks>
        private static int UnknownOrder(object x, object y) =>
            (x, y) switch
            {
                (CqlDate left, CqlDate right)         => left.Precision.CompareTo(right.Precision),
                (CqlDateTime left, CqlDateTime right) => left.Precision.CompareTo(right.Precision),
                (CqlTime left, CqlTime right)         => left.Precision.CompareTo(right.Precision),
                _                                     => UncertainComparison.CompareRanges(x, y) ?? 0,
            };
    }

    private readonly struct EqualityComparerBridge(
        CqlOperators owningCqlOperators,
        bool coalesceEqualTo = false)
        : IEqualityComparer<object>, IEqualityComparer
    {
        public new bool Equals(object? x, object? y) =>
            (x, y) is (null,null) // #REVIEW: This is overriding the spec which says that nulls are not equal
            || ReferenceEquals(x, y)
            || (owningCqlOperators.Comparer.Equals(x, y, null) ?? coalesceEqualTo);

        public int GetHashCode(object obj) =>
            owningCqlOperators.Comparer.GetHashCode(obj);
    }
}
