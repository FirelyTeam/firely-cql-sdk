/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Comparers;

partial class CqlComparers
{
    /// <summary>
    /// Asks a series of values, such as the elements of a list, whether each is known to equal itself. The comparer is
    /// looked up once for successive values of one type, and so are those of the elements when the values are tuples.
    /// </summary>
    /// <remarks>An instance keeps the last type it saw, so it is for one thread.</remarks>
    private sealed class SelfEqualityCheck(CqlComparers comparers)
    {
        private Type? _type;
        private ITypedCqlComparer? _comparer;
        private (int Index, SelfEqualityCheck Check)[]? _tupleElements;

        /// <summary>The answer of <see cref="CqlComparers.IsKnownToEqualItself"/>.</summary>
        public bool IsKnownToEqualItself(object value)
        {
            if (value.GetType() != _type)
                Select(value);

            if (_tupleElements is null)
                return _comparer?.IsKnownToEqualItself(value) ?? true;

            var tuple = (ITuple)value;
            foreach (var (index, check) in _tupleElements)
            {
                if (tuple[index] is { } element && !check.IsKnownToEqualItself(element))
                    return false;
            }

            return true;
        }

        private void Select(object value)
        {
            _type = value.GetType();
            _comparer = comparers.SelectComparer(value, GetKeyTypeForComparers(value)) as ITypedCqlComparer;
            _tupleElements = _comparer is CqlTupleTypeComparer
                ? [.. SelfEquality.TupleElementsToCheck((ITuple)value).Select(index => (index, new SelfEqualityCheck(comparers)))]
                : null;
        }
    }
}
