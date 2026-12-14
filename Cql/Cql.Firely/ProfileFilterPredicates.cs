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
    /// Building blocks for the predicates in the <see cref="IRetrieveProfileFilter"/> tables.
    /// </summary>
    internal static class ProfileFilterPredicates
    {
        internal const string Loinc = "http://loinc.org";
        internal const string ObservationCategory = "http://terminology.hl7.org/CodeSystem/observation-category";
        internal const string ConditionCategory = "http://terminology.hl7.org/CodeSystem/condition-category";
        internal const string USCoreConditionCategory = "http://hl7.org/fhir/us/core/CodeSystem/condition-category";
        internal const string DiagnosticServiceSection = "http://terminology.hl7.org/CodeSystem/v2-0074";
        internal const string CarePlanCategory = "http://hl7.org/fhir/us/core/CodeSystem/careplan-category";

        /// <summary>
        /// Returns <see langword="true"/> when the concept has a coding with the given system and one of the given codes.
        /// </summary>
        internal static bool HasCoding(this CodeableConcept? concept, string system, params string[] codes) =>
            concept?.Coding is { } codings
            && codings.Exists(c => string.Equals(c.System, system, StringComparison.Ordinal)
                                   && Array.IndexOf(codes, c.Code) >= 0);

        /// <summary>
        /// Returns <see langword="true"/> when any of the concepts has a coding with the given system and one of the given codes.
        /// </summary>
        internal static bool HasCoding(this List<CodeableConcept>? concepts, string system, params string[] codes) =>
            concepts is not null && concepts.Exists(c => c.HasCoding(system, codes));

        /// <summary>
        /// A coding with the given system and one of the given codes.
        /// </summary>
        internal static Predicate<Coding> CodingIn(string system, params string[] codes) =>
            c => string.Equals(c.System, system, StringComparison.Ordinal) && Array.IndexOf(codes, c.Code) >= 0;

        /// <summary>
        /// A resource with a primary coding (<see cref="ICoded.ToCodings"/>) that satisfies <paramref name="primaryCode"/>.
        /// </summary>
        internal static Predicate<Resource> WithPrimaryCode(Predicate<Coding> primaryCode) =>
            r => r is ICoded coded && coded.ToCodings().Any(c => primaryCode(c));

        /// <summary>
        /// An Observation with one of the given observation-category codes.
        /// </summary>
        internal static Predicate<Resource> ObservationWithCategory(params string[] categories) =>
            r => r is Observation o && o.Category.HasCoding(ObservationCategory, categories);

        /// <summary>
        /// Combines two predicates; an instance must satisfy both.
        /// </summary>
        internal static Predicate<Resource> And(this Predicate<Resource> first, Predicate<Resource> second) =>
            r => first(r) && second(r);

        /// <summary>
        /// A Condition with one of the given condition-category codes.
        /// </summary>
        internal static Predicate<Resource> ConditionWithCategory(params string[] categories) =>
            r => r is Condition c && c.Category.HasCoding(ConditionCategory, categories);

        /// <summary>
        /// A Condition with a category from the US Core problem or health concern value set:
        /// <c>problem-list-item</c> of the HL7 condition-category code system, or <c>health-concern</c> of the
        /// US Core condition-category code system.
        /// </summary>
        internal static readonly Predicate<Resource> ConditionWithProblemOrHealthConcernCategory =
            r => r is Condition c
                 && (c.Category.HasCoding(ConditionCategory, "problem-list-item")
                     || c.Category.HasCoding(USCoreConditionCategory, "health-concern"));
    }
}
