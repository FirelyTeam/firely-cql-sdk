/*
 * Copyright (c) 2023, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */


using Hl7.Cql.Primitives;

namespace Hl7.Cql.Comparers;

partial class CqlComparers
{
    private class CqlTupleTypeComparer(CqlComparers memberComparer) :
        CqlComparer<ITuple?>(CqlComparerEqualsImplementation.Compare)
    {
        private CqlComparers MemberComparer { get; } = memberComparer ?? throw new ArgumentNullException(nameof(memberComparer));

        /// <summary>
        /// Equivalence is decided by the elements' comparers, since an element can equal another in representation yet
        /// not be equivalent to it, such as a concept without codes.
        /// </summary>
        protected override bool DefaultEqualityImpliesEquivalence => false;

        /// <summary>
        /// A tuple is known to equal itself when each of its elements is, or is null.
        /// </summary>
        public override bool IsKnownToEqualItself(ITuple value)
        {
            var answer = SelfEquality.Of(value);
            return !answer.CanBeUnknown || areElementsKnown();

            bool areElementsKnown()
            {
                if (answer.OtherTupleElements is not { } elements)
                {
                    for (var i = 0; i < value.Length; i++)
                    {
                        if (value[i] is { } element && !MemberComparer.IsKnownToEqualItself(element))
                            return false;
                    }

                    return true;
                }

                if (answer.AreUncertaintiesCertain is { } areCertain && !areCertain(value))
                    return false;

                foreach (var (index, check) in elements)
                {
                    if (value[index] is { } element && !(check?.IsKnownToEqualItself(element) ?? MemberComparer.IsKnownToEqualItself(element)))
                        return false;
                }

                return true;
            }
        }

        protected override int? CompareValues(
            ITuple x,
            ITuple y,
            string? precision)
        {
            // Check the "type" via the metadata
            if (x.Length == 0 || x.Length != y.Length)
                return null;

            var xMetadata = x[0] as CqlTupleMetadata;
            var yMetadata = y[0] as CqlTupleMetadata;
            if (xMetadata == null || xMetadata != yMetadata)
                return null;

            // Tuple equality is a conjunction (three-valued AND) of element comparisons.
            // CQL spec: equality returns true if and only if the tuples are of the same type,
            // and the values for all elements that have values, by name, are equal,
            // defined as a conjunction of equality comparisons.
            // In three-valued logic: false AND null = false, null AND true = null.
            // Handle null elements explicitly because MemberComparer.CompareMembers uses ordering
            // semantics (null < non-null = -1) whereas equality requires null propagation.
            // NOTE: This logic is also duplicated in LegacyTupleBaseTypeComparer
            // (CqlToElmTests/XmlTest.cs) for testing purposes.
            bool hasNull = false;
            for (int i = 1; i < x.Length; i++)
            {
                if (x[i] is null || y[i] is null)
                {
                    if (x[i] is not null || y[i] is not null)
                        hasNull = true; // one null, one non-null → unknown
                    continue;           // both null → equal for this element
                }

                var compare = MemberComparer.CompareMembers(x[i], y[i], precision);
                if (compare is null)
                    hasNull = true;
                else if (compare is not 0)
                    return compare;
            }

            return hasNull ? null : 0;
        }

        protected override bool EquivalentValues(
            ITuple x,
            ITuple y,
            string? precision)
        {
            // Check the "type" via the metadata
            if (x!.Length == 0 || x.Length != y!.Length)
                return false;

            var xMetadata = x[0] as CqlTupleMetadata;
            var yMetadata = y[0] as CqlTupleMetadata;
            if (xMetadata == null || xMetadata != yMetadata)
                return false;

            // Compare the items on the tuple
            for (int i = 1; i < x.Length; i++)
            {
                var equivalent = MemberComparer.Equivalent(x[i], y[i], precision);
                if (!equivalent)
                    return false;
            }

            return true;
        }

        protected override int GetHashCodeValue(ITuple value)
        {
            // This comparer is registered for ITuple (CqlComparers.cs:59), so System.ValueTuple
            // (Length == 0) can reach here and value[0] would throw.  GetHashCodeForNull() returns
            // typeof(T).GetHashCode() — a per-type constant — so every zero-length tuple gets the
            // same hash.  CompareValuesShared short-circuits via EqualityComparer<T>.Default.Equals
            // before CompareValues is reached, so two empty tuples compare equal (0); equal values
            // must hash identically, and a type-level constant satisfies that precisely because it
            // is the same value for every instance.  Using anything "deterministic per instance"
            // instead would silently break the contract.
            if (value.Length == 0)
                return GetHashCodeForNull();

            var hash = new HashCode();
            // Slot 0 is CqlTupleMetadata (type identity), which is not registered in CqlComparers.
            // Hash it directly; tuple members start at slot 1 and are hashed via MemberComparer.
            hash.Add(value[0]);
            for (int i = 1; i < value.Length; i++)
                hash.Add(value[i] is null ? 0 : MemberComparer.GetHashCode(value[i]!));

            return hash.ToHashCode();
        }
    }
}
