/*
 * Copyright (c) 2024, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */
using Fhir.Metrics;
using Hl7.Cql.Comparers;
using Hl7.Cql.Conversion;
using Hl7.Cql.Runtime;
using Hl7.Fhir.Introspection;
using Hl7.Fhir.Model;

namespace Hl7.Cql.Fhir
{
    /// <summary>
    /// Defines behavior options to configure the CQL context for FHIR model binding.
    /// </summary>
    public class FhirCqlContextOptions
    {
        /// <summary>
        /// Gets the default CQL options.
        /// </summary>
        public static readonly FhirCqlContextOptions Default = new();

        /// <summary>
        /// When not <see langword="null"/>, two FHIR resources of the same type will be compared only by their <see cref="Resource.Id"/> property
        /// using the value of this property. Resources of different types are never equal, whatever their ids.
        /// When <see langword="null"/>, FHIR resources will compared using Tuple equality behavior as defined in the specification.
        /// </summary>
        public StringComparer? ResourceIdComparer { get; init; } = StringComparer.OrdinalIgnoreCase;

        /// <summary>
        /// Defines the behavior when checking if a code exists in a collection of codes.
        /// </summary>
        public CodeInOperatorSemantics CodeInOperatorType { get; init; } = CodeInOperatorSemantics.Equivalent;

        /// <summary>
        /// Enum to house the options for checking if a <see cref="Code"/> exists in a list of <see cref="Code"/>
        /// </summary>
        public enum CodeInOperatorSemantics
        {
            /// <summary>
            /// Forces the use of the <see cref="CqlCodeCqlComparer"/>
            /// </summary>
            Equals,
            /// <summary>
            /// Forces the use of the <see cref="CqlCodeCqlEquivalentComparer"/>
            /// </summary>
            Equivalent
        }

        /// <summary>
        /// The default <see cref="ModelInspector"/> to use is <see cref="ModelInfo.ModelInspector"/>, unless otherwise overridden here.
        /// </summary>
        /// <remarks>Changing this value, will create a new <see cref="TypeConverter"/>, unless a custom one was provided in <see cref="OverrideTypeConverter"/>.</remarks>
        public ModelInspector? OverrideModelInspector { get; init; }

        /// <summary>
        /// The timezone offset the <see cref="TypeConverter"/> uses when a value without an offset has to be
        /// emitted as a FHIR <c>dateTime</c> carrying a time component, which FHIR requires to have an offset.
        /// When <see langword="null"/>, the offset of the <c>now</c> argument — the timestamp of the evaluation
        /// request — is used; when that is <see langword="null"/> too, UTC is used, which matches the UTC
        /// evaluation timestamp the engine synthesizes when <c>now</c> is omitted. Must be a whole number of
        /// minutes within ±14:00.
        /// </summary>
        /// <remarks>
        /// CQL evaluation already gives every <c>DateTime</c> with a time component the evaluation request's offset,
        /// so this only applies to offset-less values built outside CQL evaluation, such as in host code.
        /// Changing this value, will create a new <see cref="TypeConverter"/>, unless a custom one was provided in <see cref="OverrideTypeConverter"/>.</remarks>
        /// <exception cref="ArgumentOutOfRangeException">The value is not a whole number of minutes within ±14:00.</exception>
        public TimeSpan? OverrideConverterTimezoneOffset
        {
            get => _overrideConverterTimezoneOffset;
            // Validated here rather than where the converter is built, so an unusable offset is reported
            // against this property, at the point the options are constructed.
            init => _overrideConverterTimezoneOffset =
                FhirTypeConverter.ValidateDefaultTimezoneOffset(value, nameof(OverrideConverterTimezoneOffset));
        }

        private readonly TimeSpan? _overrideConverterTimezoneOffset;

        /// <summary>
        /// The default <see cref="TypeConverter"/> to use is
        /// <see cref="FhirTypeConverter.Create(ModelInspector,Nullable{TimeSpan},bool)"/>, unless otherwise overridden here.
        /// </summary>
        public TypeConverter? OverrideTypeConverter { get; init; }

        /// <summary>
        /// When <see langword="true"/>, the first conversion of a FHIR <c>date</c>, <c>dateTime</c>,
        /// <c>instant</c> or <c>time</c> element to a CQL value leaves that value on the element, as an annotation
        /// of a type internal to this SDK, and a later conversion of the same element returns it.
        /// The default is <see langword="false"/>: every conversion builds a new CQL value.
        /// </summary>
        /// <remarks>
        /// <para>Enable this when CQL logic reads the same elements several times during an evaluation. An element
        /// that is converted once costs more time and allocation than without this option, and every converted
        /// element keeps its CQL value for as long as the element lives.</para>
        /// <para>Conversion results are the same with and without this option. An element whose value or
        /// <c>time-precision</c> extension changed is converted again. Two conversions of one element return the
        /// same CQL value instance, so treat a converted value as immutable.</para>
        /// <para>Only these four types are held because only their conversion parses text: a FHIR date or time keeps
        /// its value as ISO 8601 text, which every conversion parses again. A <c>Coding</c>, <c>CodeableConcept</c>
        /// or <c>Quantity</c> converts by copying values that the FHIR parser already made, and a <c>Period</c>
        /// converts its <c>start</c> and <c>end</c> elements, which this option holds.</para>
        /// <para>Changing this value, will create a new <see cref="TypeConverter"/>, unless a custom one was
        /// provided in <see cref="OverrideTypeConverter"/>. A custom converter decides for itself: create it with
        /// <see cref="FhirTypeConverter.Create(ModelInspector,Nullable{TimeSpan},bool)"/> to hold values.</para>
        /// </remarks>
        public bool HoldConvertedDateTimeValues { get; init; }

        /// <summary>
        /// The <see cref="IMetricService"/> to use for all UCUM units, or <see langword="null"/> to use the default service.
        /// Inject a custom implementation here.
        /// </summary>
        /// <remarks>
        /// Comparison, conversion and arithmetic of quantities give the answers of this service as they are, also for two
        /// quantities in the same unit. CQL values are exact numbers, so use a service that calculates exactly: one that
        /// rounds to significant digits makes <c>5.5 'mg' / 2.0</c> give <c>2.8 'mg'</c>.
        /// </remarks>
        public IMetricService? MetricService { get; init; }

        /// <summary>
        /// The default <see cref="IRetrieveProfileFilter"/> to use is <see cref="CompositeRetrieveProfileFilter.Default"/>
        /// (the QICore, US Core and US Quality Core profiles), unless otherwise overridden here. Provide an implementation returning <see langword="null"/> for every
        /// template id to disable profile-based retrieve filtering.
        /// </summary>
        public IRetrieveProfileFilter? OverrideRetrieveProfileFilter { get; init; }

        /// <summary>
        /// When not <see langword="null"/>, the created context memoizes definition/expression results in a cache
        /// created from this profile. When <see langword="null"/>, the context is created without a cache and every
        /// reference to a definition re-evaluates it.
        /// </summary>
        /// <remarks>
        /// A cached context returns the results computed against the data the context was created with, so only
        /// enable this for a context whose data does not change while it is being evaluated. Use
        /// <see cref="EvaluationCacheProfile.Concurrent"/> when several threads evaluate definitions over one
        /// context; that also requires the thread-safety contract documented on <see cref="CqlContext"/>:
        /// definitions and parameters fully populated before the fan-out and not mutated during it, and a data
        /// source and value set implementation that tolerate concurrent reads.
        /// </remarks>
        public EvaluationCacheProfile? EvaluationCache { get; init; }
    }
}
