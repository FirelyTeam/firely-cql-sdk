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
    /// A <see cref="IRetrieveProfileFilter"/> that asks each of its filters in turn and uses the first one that
    /// knows the profile.
    /// </summary>
    /// <remarks>
    /// The split of a profile's constraint into its primary code and the rest
    /// (<see cref="IRetrieveProfileCodeFilter"/>) comes from that same filter, when it provides one.
    /// </remarks>
    public class CompositeRetrieveProfileFilter : IRetrieveProfileCodeFilter
    {
        /// <summary>
        /// The filter used when none is configured: the QICore, US Core and US Quality Core profiles.
        /// </summary>
        public static readonly CompositeRetrieveProfileFilter Default = new(
            QICoreRetrieveProfileFilter.Default,
            USCoreRetrieveProfileFilter.Default,
            USQualityCoreRetrieveProfileFilter.Default);

        private readonly IRetrieveProfileFilter[] _filters;

        /// <summary>
        /// Creates a filter that consults <paramref name="filters"/> in order.
        /// </summary>
        /// <exception cref="ArgumentNullException">When <paramref name="filters"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">When one of the <paramref name="filters"/> is <see langword="null"/>.</exception>
        public CompositeRetrieveProfileFilter(params IRetrieveProfileFilter[] filters)
        {
            ArgumentNullException.ThrowIfNull(filters);
            if (Array.IndexOf(filters, null) >= 0)
                throw new ArgumentException("A filter must not be null.", nameof(filters));
            _filters = [.. filters];
        }

        /// <inheritdoc/>
        public Predicate<Resource>? GetFilter(string templateId)
        {
            foreach (var filter in _filters)
            {
                if (filter.GetFilter(templateId) is { } predicate)
                    return predicate;
            }

            return null;
        }

        /// <inheritdoc/>
        public bool TryGetPrimaryCodeFilter(
            string templateId,
            [NotNullWhen(true)] out Predicate<Coding>? primaryCode,
            out Predicate<Resource>? remainder)
        {
            foreach (var filter in _filters)
            {
                if (filter.GetFilter(templateId) is null)
                    continue;

                if (filter is IRetrieveProfileCodeFilter codeFilter)
                    return codeFilter.TryGetPrimaryCodeFilter(templateId, out primaryCode, out remainder);

                break;
            }

            primaryCode = null;
            remainder = null;
            return false;
        }
    }
}
