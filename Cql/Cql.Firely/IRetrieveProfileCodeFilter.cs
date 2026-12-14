/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Fhir.Model;

namespace Hl7.Cql.Fhir
{
    /// <summary>
    /// A <see cref="IRetrieveProfileFilter"/> that can state separately the part of a profile's constraint
    /// that tests the instance's primary code, the codings <see cref="ICoded.ToCodings"/> returns.
    /// </summary>
    /// <remarks>
    /// A data source that already holds the primary codings of its instances, such as
    /// <see cref="BundleDataSource"/>, tests them directly instead of walking each instance again, and
    /// combines the test with the code or value set filter of the retrieve in a single pass.
    /// </remarks>
    public interface IRetrieveProfileCodeFilter : IRetrieveProfileFilter
    {
        /// <summary>
        /// Splits the constraint of the profile into a test on the instance's primary code and the rest.
        /// </summary>
        /// <param name="templateId">The canonical url of the profile the retrieve was declared against.</param>
        /// <param name="primaryCode">
        /// A test that at least one of the instance's primary codings must satisfy.
        /// </param>
        /// <param name="remainder">
        /// The rest of the constraint, or <see langword="null"/> when the primary code is all the profile constrains.
        /// </param>
        /// <returns>
        /// <see langword="true"/> when the profile constrains the primary code. <see cref="IRetrieveProfileFilter.GetFilter"/>
        /// then accepts exactly the instances that implement <see cref="ICoded"/>, have a primary coding that satisfies
        /// <paramref name="primaryCode"/>, and satisfy <paramref name="remainder"/> when it is not <see langword="null"/>.
        /// <see langword="false"/> when the profile does not constrain the primary code, or is unknown.
        /// </returns>
        bool TryGetPrimaryCodeFilter(
            string templateId,
            [NotNullWhen(true)] out Predicate<Coding>? primaryCode,
            out Predicate<Resource>? remainder);
    }
}
