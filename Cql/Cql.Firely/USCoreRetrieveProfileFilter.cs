/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Fhir.Model;
using static Hl7.Cql.Fhir.ProfileFilterPredicates;

namespace Hl7.Cql.Fhir
{
    /// <summary>
    /// A <see cref="IRetrieveProfileFilter"/> for the US Core profiles that fix a discriminating element,
    /// such as the vital-sign profiles (a fixed LOINC code) and the condition and observation profiles
    /// that require a category.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Derived from US Core 6.1.0.</b> The profile canonical urls and the discriminating elements below
    /// are hardcoded from that version of the implementation guide
    /// (<see href="http://hl7.org/fhir/us/core/STU6.1/">US Core STU6.1</see>), not read from the profile
    /// definitions at runtime. Only elements a conformant instance must carry are used (a required fixed or
    /// pattern code, or a required category slice). Profiles without such an element, for example
    /// <c>us-core-simple-observation</c>, <c>us-core-observation-clinical-result</c> or
    /// <c>us-core-encounter</c>, have no filter and their retrieves remain unfiltered.
    /// </para>
    /// <para>
    /// Only the data of the instance is inspected; declared profiles (<c>meta.profile</c>) play no role.
    /// </para>
    /// <para>
    /// The profiles that fix a code fix the Observation's primary code (<c>Observation.code</c>), so this filter
    /// also reports them through <see cref="IRetrieveProfileCodeFilter"/>.
    /// </para>
    /// </remarks>
    public class USCoreRetrieveProfileFilter : IRetrieveProfileCodeFilter
    {
        /// <summary>
        /// The default instance.
        /// </summary>
        public static readonly USCoreRetrieveProfileFilter Default = new();

        private const string USCore = "http://hl7.org/fhir/us/core/StructureDefinition/";

        // Hardcoded from US Core 6.1.0 (http://hl7.org/fhir/us/core/STU6.1/). Keep these tables in sync when the
        // SDK targets a new US Core version.

        // Profiles that fix the primary code (Observation.code) to a LOINC code.
        private static readonly IReadOnlyDictionary<string, Predicate<Coding>> PrimaryCodeByProfile =
            new Dictionary<string, Predicate<Coding>>
            {
                // Vital signs (the vital-signs base profile only fixes the category; see below).
                [USCore + "us-core-blood-pressure"] = CodingIn(Loinc, "85354-9"),
                [USCore + "us-core-bmi"] = CodingIn(Loinc, "39156-5"),
                [USCore + "us-core-body-height"] = CodingIn(Loinc, "8302-2"),
                [USCore + "us-core-body-temperature"] = CodingIn(Loinc, "8310-5"),
                [USCore + "us-core-body-weight"] = CodingIn(Loinc, "29463-7"),
                [USCore + "us-core-head-circumference"] = CodingIn(Loinc, "9843-4"),
                [USCore + "us-core-heart-rate"] = CodingIn(Loinc, "8867-4"),
                [USCore + "us-core-respiratory-rate"] = CodingIn(Loinc, "9279-1"),
                [USCore + "us-core-pulse-oximetry"] = CodingIn(Loinc, "59408-5", "2708-6"),
                [USCore + "pediatric-bmi-for-age"] = CodingIn(Loinc, "59576-9"),
                [USCore + "pediatric-weight-for-height"] = CodingIn(Loinc, "77606-2"),
                [USCore + "head-occipital-frontal-circumference-percentile"] = CodingIn(Loinc, "8289-1"),

                // Other observations with a fixed code.
                [USCore + "us-core-observation-occupation"] = CodingIn(Loinc, "11341-5"),
                [USCore + "us-core-observation-pregnancyintent"] = CodingIn(Loinc, "86645-9"),
                [USCore + "us-core-observation-pregnancystatus"] = CodingIn(Loinc, "82810-3"),
                [USCore + "us-core-observation-sexual-orientation"] = CodingIn(Loinc, "76690-7"),
            };

        // Profiles that constrain an element other than the primary code.
        private static readonly IReadOnlyDictionary<string, Predicate<Resource>> OtherFiltersByProfile =
            new Dictionary<string, Predicate<Resource>>
            {
                // The vital-signs base profile fixes only the category.
                [USCore + "us-core-vital-signs"] = ObservationWithCategory("vital-signs"),

                // Observations with a required category.
                [USCore + "us-core-observation-lab"] = ObservationWithCategory("laboratory"),
                [USCore + "us-core-observation-screening-assessment"] = ObservationWithCategory("survey"),

                // Conditions with a required category.
                [USCore + "us-core-condition-encounter-diagnosis"] = ConditionWithCategory("encounter-diagnosis"),
                [USCore + "us-core-condition-problems-health-concerns"] = ConditionWithCategory("problem-list-item", "health-concern"),

                // Other resources with a required category.
                [USCore + "us-core-diagnosticreport-lab"] = r => r is DiagnosticReport d && d.Category.HasCoding(DiagnosticServiceSection, "LAB"),
                [USCore + "us-core-careplan"] = r => r is CarePlan c && c.Category.HasCoding(CarePlanCategory, "assess-plan"),
            };

        // Every profile with a filter. Declared after the two tables it combines, so they are initialized first.
        private static readonly IReadOnlyDictionary<string, Predicate<Resource>> FiltersByProfile = BuildFilters();

        private static Dictionary<string, Predicate<Resource>> BuildFilters()
        {
            var filters = PrimaryCodeByProfile.ToDictionary(p => p.Key, p => WithPrimaryCode(p.Value));
            foreach (var (profile, filter) in OtherFiltersByProfile)
                filters.Add(profile, filter);
            return filters;
        }

        /// <inheritdoc/>
        public Predicate<Resource>? GetFilter(string templateId) =>
            FiltersByProfile.TryGetValue(templateId, out var filter) ? filter : null;

        /// <inheritdoc/>
        public bool TryGetPrimaryCodeFilter(
            string templateId,
            [NotNullWhen(true)] out Predicate<Coding>? primaryCode,
            out Predicate<Resource>? remainder)
        {
            remainder = null;
            return PrimaryCodeByProfile.TryGetValue(templateId, out primaryCode);
        }
    }
}
