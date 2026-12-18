/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Comparers;
using Hl7.Fhir.Model;

namespace Hl7.Cql.Fhir.Comparers
{
    /// <summary>
    /// Compares two resources of the same type by their ids alone. Resources of different types are never equal or
    /// equivalent, whatever their ids, and have no order.
    /// </summary>
    internal class ResourceIdCqlComparer(ICqlComparer<string> idComparer) :
        CqlComparerWrapper<Resource, string>(idComparer, r => r.Id)
    {
        private ICqlComparer<string> IdComparer { get; } = idComparer;

        private static bool AreOfSameType(Resource x, Resource y) =>
            string.Equals(x.TypeName, y.TypeName, StringComparison.Ordinal);

        protected override bool CanCompare(
            object x,
            object y) =>
            x is Resource rx && y is Resource ry && AreOfSameType(rx, ry);

        protected override int? CompareValues(
            [DisallowNull] Resource x,
            [DisallowNull] Resource y,
            string? precision) =>
            AreOfSameType(x, y) ? base.CompareValues(x, y, precision) : null;

        protected override bool? EqualsValues(
            [DisallowNull] Resource x,
            [DisallowNull] Resource y,
            string? precision) =>
            AreOfSameType(x, y) ? base.EqualsValues(x, y, precision) : false;

        /// <summary>
        /// Two resources are equivalent exactly when they are of the same type and <see cref="IdComparer"/> compares
        /// their ids as the same, as for resource equality: the configured id comparer decides resource identity for
        /// both operators, not the CQL string equivalence, which ignores case.
        /// </summary>
        protected override bool EquivalentValues(
            [DisallowNull] Resource x,
            [DisallowNull] Resource y,
            string? precision) =>
            AreOfSameType(x, y) && IdComparer.Compare(x.Id, y.Id, precision) == 0;

        protected override int GetHashCodeValue([DisallowNull] Resource value) =>
            HashCode.Combine(StringComparer.Ordinal.GetHashCode(value.TypeName), base.GetHashCodeValue(value));
    }
}
