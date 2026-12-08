/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Fhir.Model;
using static Hl7.Cql.Fhir.ProfileFilterPredicates;
using Task = Hl7.Fhir.Model.Task;

namespace Hl7.Cql.Fhir
{
    /// <summary>
    /// A <see cref="IRetrieveProfileFilter"/> for the US Quality Core profiles: the negation profiles and their
    /// positive counterparts, and the profiles that inherit a required category from US Core.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Derived from US Quality Core 0.5.0.</b> The profile canonical urls and the discriminating elements
    /// below are hardcoded from that version of the implementation guide
    /// (<see href="http://fhir.org/guides/onc/us-quality-core/">US Quality Core</see>), not read from the
    /// profile definitions at runtime.
    /// </para>
    /// <para>
    /// A positive profile excludes instances in the negated state rather than requiring the opposite value.
    /// For example, <c>us-quality-core-devicerequest</c> fixes the <c>doNotPerform</c> modifier extension to
    /// <see langword="false"/>, but a device request without that extension is returned by its retrieve as well.
    /// </para>
    /// <para>
    /// Only the data of the instance is inspected; declared profiles (<c>meta.profile</c>) play no role.
    /// </para>
    /// </remarks>
    public class USQualityCoreRetrieveProfileFilter : IRetrieveProfileFilter
    {
        /// <summary>
        /// The default instance.
        /// </summary>
        public static readonly USQualityCoreRetrieveProfileFilter Default = new();

        private const string USQualityCore = "http://fhir.org/guides/onc/us-quality-core/StructureDefinition/";

        private const string DeviceRequestDoNotPerform = "http://hl7.org/fhir/5.0/StructureDefinition/extension-DeviceRequest.doNotPerform";

        private static readonly Predicate<Resource> NotCancelled = r => r is not Observation { Status: ObservationStatus.Cancelled };

        private static bool IsDeviceNotRequested(DeviceRequest request) =>
            request.ModifierExtension.Exists(e => e.Url == DeviceRequestDoNotPerform && e.Value is FhirBoolean { Value: true });

        // Hardcoded from US Quality Core 0.5.0 (http://fhir.org/guides/onc/us-quality-core/). Keep this table in sync
        // when the SDK targets a new US Quality Core version.
        private static readonly IReadOnlyDictionary<string, Predicate<Resource>> FiltersByProfile =
            new Dictionary<string, Predicate<Resource>>
            {
                // Negation profiles: require the fixed discriminator.
                [USQualityCore + "us-quality-core-servicenotrequested"] = r => r is ServiceRequest { DoNotPerform: true },
                [USQualityCore + "us-quality-core-medicationnotrequested"] = r => r is MedicationRequest { DoNotPerform: true },
                [USQualityCore + "us-quality-core-devicenotrequested"] = r => r is DeviceRequest d && IsDeviceNotRequested(d),
                [USQualityCore + "us-quality-core-procedurenotdone"] = r => r is Procedure { Status: EventStatus.NotDone },
                [USQualityCore + "us-quality-core-observationcancelled"] = r => r is Observation { Status: ObservationStatus.Cancelled },
                [USQualityCore + "us-quality-core-immunizationnotdone"] = r => r is Immunization { Status: Immunization.ImmunizationStatusCodes.NotDone },
                [USQualityCore + "us-quality-core-medicationadministrationnotdone"] = r => r is MedicationAdministration { Status: MedicationAdministration.MedicationAdministrationStatusCodes.NotDone },
                [USQualityCore + "us-quality-core-medicationdispensedeclined"] = r => r is MedicationDispense { Status: MedicationDispense.MedicationDispenseStatusCodes.Declined },
                [USQualityCore + "us-quality-core-communicationnotdone"] = r => r is Communication { Status: EventStatus.NotDone },
                [USQualityCore + "us-quality-core-taskrejected"] = r => r is Task { Status: Task.TaskStatus.Rejected },

                // Positive counterparts: exclude instances in the negated state.
                [USQualityCore + "us-quality-core-servicerequest"] = r => r is not ServiceRequest { DoNotPerform: true },
                [USQualityCore + "us-quality-core-medicationrequest"] = r => r is not MedicationRequest { DoNotPerform: true },
                [USQualityCore + "us-quality-core-devicerequest"] = r => r is not DeviceRequest d || !IsDeviceNotRequested(d),
                [USQualityCore + "us-quality-core-procedure"] = r => r is not Procedure { Status: EventStatus.NotDone },
                [USQualityCore + "us-quality-core-immunization"] = r => r is not Immunization { Status: Immunization.ImmunizationStatusCodes.NotDone },
                [USQualityCore + "us-quality-core-medicationadministration"] = r => r is not MedicationAdministration { Status: MedicationAdministration.MedicationAdministrationStatusCodes.NotDone },
                [USQualityCore + "us-quality-core-medicationdispense"] = r => r is not MedicationDispense { Status: MedicationDispense.MedicationDispenseStatusCodes.Declined },
                [USQualityCore + "us-quality-core-communication"] = r => r is not Communication { Status: EventStatus.NotDone },
                [USQualityCore + "us-quality-core-task"] = r => r is not Task { Status: Task.TaskStatus.Rejected },
                [USQualityCore + "us-quality-core-observation-clinical-result"] = NotCancelled,
                [USQualityCore + "us-quality-core-simple-observation"] = NotCancelled,
                [USQualityCore + "us-quality-core-nonpatient-observation"] = NotCancelled,

                // Profiles that fix other elements.
                [USQualityCore + "us-quality-core-claimresponse"] = r => r is ClaimResponse { Status: FinancialResourceStatusCodes.Active, Use: ClaimUseCode.Preauthorization },

                // Profiles with a required category (inherited from US Core), which are also not cancelled.
                [USQualityCore + "us-quality-core-observation-lab"] = ObservationWithCategory("laboratory").And(NotCancelled),
                [USQualityCore + "us-quality-core-observation-screening-assessment"] = ObservationWithCategory("survey").And(NotCancelled),
                [USQualityCore + "us-quality-core-condition-encounter-diagnosis"] = ConditionWithCategory("encounter-diagnosis"),
                [USQualityCore + "us-quality-core-condition-problems-health-concerns"] = ConditionWithProblemOrHealthConcernCategory,
                [USQualityCore + "us-quality-core-diagnosticreport-lab"] = r => r is DiagnosticReport d && d.Category.HasCoding(DiagnosticServiceSection, "LAB"),
                [USQualityCore + "us-quality-core-careplan"] = r => r is CarePlan c && c.Category.HasCoding(CarePlanCategory, "assess-plan"),
            };

        /// <inheritdoc/>
        public Predicate<Resource>? GetFilter(string templateId) =>
            FiltersByProfile.TryGetValue(templateId, out var filter) ? filter : null;
    }
}
