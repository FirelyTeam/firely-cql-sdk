/*
 * Copyright (c) 2023, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Comparers;
using Hl7.Cql.Fhir.Comparers;
using Hl7.Fhir.Model;
using Hl7.Cql.Abstractions.Infrastructure;

namespace Hl7.Cql.Fhir.Extensions
{
    /// <summary>
    /// Extension class for configuring comparers for the Firely SDK.
    /// </summary>
    internal static class CqlComparersExtensions
    {
        /// <summary>
        /// Add comparison operators for the POCO types provided by the Firely SDK.
        /// </summary>
        /// <param name="comparers"></param>
        /// <returns></returns>
        public static CqlComparers AddFhirComparers(this CqlComparers comparers)
        {
            comparers.Register(typeof(Canonical), new IValueComparer<string?>());
            comparers.Register(typeof(Code), new IValueComparer<string?>());
            comparers.Register(typeof(Date), new IValueComparer<string?>());
            comparers.Register(typeof(FhirBoolean), new IValueComparer<bool?>());
            comparers.Register(typeof(FhirDateTime), new IValueComparer<string?>());
            comparers.Register(typeof(FhirDecimal), new IValueComparer<decimal?>());
            comparers.Register(typeof(FhirString), new IValueComparer<string?>());
            comparers.Register(typeof(FhirUri), new IValueComparer<string?>());
            comparers.Register(typeof(FhirUrl), new IValueComparer<string?>());
            comparers.Register(typeof(Id), new IValueComparer<string>());
            comparers.Register(typeof(Integer), new IValueComparer<int?>());
            comparers.Register(typeof(Instant), new IValueComparer<DateTimeOffset?>());
            comparers.Register(typeof(Markdown), new IValueComparer<string?>());
            comparers.Register(typeof(Oid), new IValueComparer<string?>());
            comparers.Register(typeof(PositiveInt), new IValueComparer<int?>());
            comparers.Register(typeof(Time), new IValueComparer<string?>());
            comparers.Register(typeof(UnsignedInt), new IValueComparer<int?>());
            comparers.Register(typeof(Uuid), new IValueComparer<string?>());
            comparers.Register(typeof(Identifier), new IdentifierComparer(comparers, comparers));

            comparers.Register(typeof(Code<>), (type, self) =>
            {
                Type codeType = type.GetGenericArguments()[0];
                Trace.Assert(codeType.IsEnum());
                Type comparerType = typeof(CodeOfEnumCqlComparer<>).MakeGenericType(codeType);
                ICqlComparer codeOfEnumCqlComparerInstance = (ICqlComparer)comparerType.InvokeMember(
                    nameof(CodeOfEnumCqlComparer<DummyEnum>.Instance),
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.GetProperty,
                    null, null, [])!;

                CodeOfTComparer codeOfTComparer = new CodeOfTComparer(codeOfEnumCqlComparerInstance);
                return codeOfTComparer;
            });

             // This is important to ensure the step above works correctly.
            comparers.ConfigureTypeSwapPredicates(typeSwapPredicates =>
            {
                // This ensures that the FHIR Code type is considered higher priority (comparand on left) than the CQL Code type (comparand of right).
                return typeSwapPredicates.Add(("FhirTypeHigherPriorityThanCqlType", ShouldSwap: (xType, yType) => xType.Namespace!.StartsWith("Hl7.Cql") && yType.Namespace!.StartsWith("Hl7.Fhir")));
            });

            BaseComparer baseComparer = new(comparers);
            comparers.Register(typeof(CodeableConcept), new CodeableConceptVsCqlCodeComparer(baseComparer));
            comparers.Register(typeof(Base), baseComparer);

            return comparers;
        }

        /// <remarks>
        /// It is impossible to get a nameof of a member on a type definition, e.g. nameof(CodeOfEnumCqlComparer&lt;>.Instance),
        /// so we have to use a dummy enum type here. We can also not substitute the type parameter with the type <see cref="Enum"/>
        /// since it is not a struct and not an enum, even though it's the base type of all enums.
        /// </remarks>
        private enum DummyEnum {}

        /// <summary>
        /// Adds comparers for all types derived from <see cref="Resource"/> which compare two resources of the same type by their
        /// <see cref="Resource.Id"/> property only. Resources of different types are never equal.
        /// </summary>
        /// <remarks>
        /// CQL models all complex types such as FHIR resources as Tuple types.  Equality semantics for Tuples states that each property must be compared
        /// and equal for two Tuple instances to be considered equal.  For FHIR resources with their large numbers of properties, these comparisons
        /// are expensive and usually superfluous.  Comparing by resource type and ID is sufficient in nearly every use case.
        /// </remarks>
        /// <see href="https://cql.hl7.org/09-b-cqlreference.html#equal" />
        /// <param name="comparers"></param>
        /// <param name="idComparer"></param>
        /// <returns></returns>
        public static CqlComparers CompareResourcesById(this CqlComparers comparers, StringComparer idComparer)
        {
            var resourceIdComparer = new ResourceIdCqlComparer(new StringCqlComparer(idComparer));
            foreach (var type in ResourceTypes.Value)
            {
                comparers.Register(type, resourceIdComparer);
            }
            return comparers;
        }

        /// <summary>
        /// Every resource type in the model assembly. Enumerating the assembly's types to find them is a fixed cost
        /// that does not depend on the evaluation, so it is paid once rather than on every context that opts into
        /// comparing resources by id.
        /// </summary>
        private static readonly Lazy<Type[]> ResourceTypes = new(() =>
            typeof(Patient).Assembly.GetTypes().Where(t => typeof(Resource).IsAssignableFrom(t)).ToArray());
    }
}