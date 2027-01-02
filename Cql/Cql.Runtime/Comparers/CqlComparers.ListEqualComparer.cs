/*
 * Copyright (c) 2023, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Comparers;

partial class CqlComparers
{
    private class ListEqualComparer(CqlComparers elementComparer) :
        CqlComparer<IEnumerable>, IQuickHashCodeProvider
    {
        /// <summary>
        /// Equivalence is decided by the elements' comparers, even for one list against itself, since an element need
        /// not be equivalent to itself, such as a concept without codes.
        /// </summary>
        protected override bool DefaultEqualityImpliesEquivalence => false;

        /// <summary>
        /// A list is known to equal itself when each of its elements is, or is null.
        /// </summary>
        public override bool IsKnownToEqualItself(IEnumerable value)
        {
            if (!SelfEquality.Of(value).CanBeUnknown)
                return true;

            var check = new SelfEqualityCheck(elementComparer);
            foreach (var element in value)
            {
                if (element is not null && !check.IsKnownToEqualItself(element))
                    return false;
            }

            return true;
        }

        protected override int? CompareValues(
            IEnumerable x,
            IEnumerable y,
            string? precision)
        {
            var lit = x.GetEnumerator();
            using var litd = lit as IDisposable;

            var rit = y.GetEnumerator();
            using var ritd = rit as IDisposable;

            while (lit.MoveNext())
            {
                if (!rit.MoveNext())
                    return 1;
                var lv = lit.Current;
                var rv = rit.Current;
                if (lv == null)
                {
                    if (rv != null) return -1;
                }
                else if (rv == null) return 1;
                else
                {
                    var compare = elementComparer.CompareMembers(lv, rv, null);
                    if (compare != 0)
                        return compare;
                }
            }
            if (rit.MoveNext()) // the 2nd list is longer than the 1st.
                return 1;

            return 0;
        }

        protected override bool? EqualsValues(
            IEnumerable x,
            IEnumerable y,
            string? precision)
        {
            var onlyNull = true;
            var notEmpty = false;

            var lit = x.GetEnumerator();
            using var litd = lit as IDisposable;

            var rit = y.GetEnumerator();
            using var ritd = rit as IDisposable;

            while (lit.MoveNext())
            {
                if (!rit.MoveNext())
                    return false;
                notEmpty = true;
                var lv = lit.Current;
                var rv = rit.Current;
                if (lv == null)
                {
                    if (rv != null) return false;
                }
                else if (rv == null) return false;
                else
                {
                    onlyNull = false;
                    if (Comparer.Default.Compare(lv, rv) != 0)
                        return false;
                }
            }
            if (rit.MoveNext()) // the 2nd list is longer than the 1st.
                return false;

            if (notEmpty && onlyNull)
                return null;
            else
                return true;
        }

        protected override bool EquivalentValues(
            IEnumerable x,
            IEnumerable y,
            string? precision)
        {
            var lit = x.GetEnumerator();
            using var litd = lit as IDisposable;

            var rit = y.GetEnumerator();
            using var ritd = rit as IDisposable;

            while (lit.MoveNext())
            {
                if (!rit.MoveNext())
                    return false;

                var lv = lit.Current;
                var rv = rit.Current;
                if (lv == null)
                {
                    if (rv != null) return false;
                }
                else if (rv == null) return false;
                else if (elementComparer.Equivalent(lv, rv, null) == false)
                    return false;
            }
            if (rit.MoveNext()) // the 2nd list is longer than the 1st.
                return false;

            return true;
        }

        protected override int GetHashCodeValue(IEnumerable value)
        {
            int hash = typeof(IEnumerable).GetHashCode();
            var i = 1;
            foreach (var x in value)
            {
                hash ^= i++ ^ elementComparer.GetHashCode(x);
            }

            return hash;
        }

        /// <summary>
        /// The quick hash code of a list is made from the quick hash codes of its elements, in their order, and
        /// from the full hash code of an element that has no quick one. Two lists that are equal have equal
        /// elements in the same order, so they have the same quick hash code.
        /// </summary>
        public int GetQuickHashCode(object value, out bool isFull)
        {
            isFull = false;
            HashCode combined = new();
            foreach (var element in (IEnumerable)value)
                combined.Add(element is null ? 0 : elementComparer.GetQuickHashCode(element, out _));

            return combined.ToHashCode();
        }
    }
}
