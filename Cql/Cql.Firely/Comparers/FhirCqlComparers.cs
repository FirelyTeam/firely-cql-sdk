/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Runtime.CompilerServices;
using Fhir.Metrics;
using Hl7.Cql.Comparers;
using Hl7.Cql.Conversion;
using Hl7.Cql.Fhir.Extensions;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using static Hl7.Cql.Fhir.FhirCqlContextOptions;

namespace Hl7.Cql.Fhir.Comparers
{
    /// <summary>
    /// Provides the <see cref="CqlComparers"/> that a <see cref="FhirCqlContext"/> compares CQL and FHIR values with.
    /// </summary>
    internal static class FhirCqlComparers
    {
        // The key of the comparers that compare resources by all their elements.
        private static readonly object ResourceIdComparerAbsentKey = new();

        // The comparers that use the default metric service, by resource id comparer. A table holds its keys
        // weakly: the comparers of a resource id comparer are released together with it.
        private static readonly ConditionalWeakTable<object, CqlComparers> SharedWithCodeEquivalence = new();
        private static readonly ConditionalWeakTable<object, CqlComparers> SharedWithCodeEquality = new();

        // The comparers that use a metric service of the options, by options object. The table holds its keys
        // weakly: the comparers of an options object are released together with it.
        private static readonly ConditionalWeakTable<FhirCqlContextOptions, CqlComparers> SharedByOptions = new();

        /// <summary>
        /// Gets the comparers for the given options.
        /// </summary>
        /// <remarks>
        /// <para>The comparers depend on <see cref="FhirCqlContextOptions.MetricService"/>,
        /// <see cref="FhirCqlContextOptions.ResourceIdComparer"/> and <see cref="FhirCqlContextOptions.CodeInOperatorType"/>.
        /// Options without a metric service get the same instance when they have the same resource id comparer
        /// instance and the same code semantics. Options with a metric service get one instance per options object.</para>
        /// <para>The returned instance is closed for registration and is safe to use from many threads and many
        /// contexts at the same time. It holds comparers and the three settings, and no value that it compared.</para>
        /// </remarks>
        /// <param name="options">The options of the context that the comparers are for.</param>
        public static CqlComparers GetShared(FhirCqlContextOptions options)
        {
            if (options.MetricService is not null)
                return SharedByOptions.GetValue(options, static o => CreateShared(o));

            var sharedByResourceIdComparer = options.CodeInOperatorType == CodeInOperatorSemantics.Equivalent
                ? SharedWithCodeEquivalence
                : SharedWithCodeEquality;
            object resourceIdComparerKey = options.ResourceIdComparer ?? ResourceIdComparerAbsentKey;

            return sharedByResourceIdComparer.TryGetValue(resourceIdComparerKey, out var shared)
                ? shared
                : AddShared(sharedByResourceIdComparer, resourceIdComparerKey, options);
        }

        // When two threads create comparers for the same key, the table keeps the first value it is given and
        // returns that value to both threads.
        private static CqlComparers AddShared(
            ConditionalWeakTable<object, CqlComparers> sharedByResourceIdComparer,
            object resourceIdComparerKey,
            FhirCqlContextOptions options) =>
            sharedByResourceIdComparer.GetValue(resourceIdComparerKey, _ => CreateShared(options));

        private static CqlComparers CreateShared(FhirCqlContextOptions options) =>
            Create(options.MetricService, options.ResourceIdComparer, options.CodeInOperatorType).CloseRegistration();

        /// <summary>
        /// Creates comparers for the given settings that the caller owns and can register more comparers on.
        /// </summary>
        /// <param name="metricService">The metric service that compares quantities, or <see langword="null"/> for the default service.</param>
        /// <param name="resourceIdComparer">The comparer of resource ids, or <see langword="null"/> to compare resources by all their elements.</param>
        /// <param name="codeInOperatorType">Whether two codes are compared by CQL equivalence or by CQL equality.</param>
        public static CqlComparers Create(
            IMetricService? metricService,
            StringComparer? resourceIdComparer,
            CodeInOperatorSemantics codeInOperatorType)
        {
            CqlComparers comparers = new(metricService);

            // The interval comparers call Predecessor, Successor, MinValue and MaxValue on an operators object.
            // These four give the same result on every operators object. This one has an empty data source and
            // an empty value set dictionary, so the comparers reference no data of an evaluation.
            CqlOperators boundaryOperators = CqlOperators.Create(
                FhirTypeResolver.Default,
                FhirTypeConverter.Default,
                dataSource: null,
                comparers,
                valueSets: null,
                UnitConverter.Default,
                now: null,
                FhirEnumComparer.Default,
                metricService);

            comparers
                .AddIntervalComparisons(boundaryOperators)
                .AddFhirComparers();

            if (resourceIdComparer is not null)
                comparers.CompareResourcesById(resourceIdComparer);

            if (codeInOperatorType == CodeInOperatorSemantics.Equivalent)
                comparers.Register(typeof(CqlCode), new CqlCodeCqlEquivalentComparer(StringComparer.OrdinalIgnoreCase));

            return comparers;
        }
    }
}
