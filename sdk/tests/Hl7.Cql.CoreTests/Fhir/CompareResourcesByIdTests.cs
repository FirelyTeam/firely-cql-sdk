/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Comparers;
using Hl7.Cql.Fhir;
using Hl7.Cql.Fhir.Comparers;
using Hl7.Cql.Fhir.Extensions;
using Hl7.Fhir.Model;

namespace CoreTests.Fhir;

/// <summary>
/// Behavior locks for <c>CqlComparersExtensions.CompareResourcesById</c>, added alongside the
/// change (#1479) that hoists its <c>typeof(Patient).Assembly.GetTypes()</c> sweep into a
/// process-wide <c>static readonly Lazy&lt;Type[]&gt;</c>.
/// </summary>
/// <remarks>
/// That change has no observable behavior difference -- the same resource types end up registered
/// with the same <c>ResourceIdCqlComparer</c> built from the caller's <see cref="StringComparer"/>,
/// only the enumeration of the model assembly moves from per-call to once-per-process. So there is
/// no fail-first proof for any test here: every one of them passes on <c>develop</c> too, and that
/// is exactly the point. They exist to pin the registration semantics the hoist must preserve.
/// <para>
/// Two ways of breaking those semantics do fail here: a type list that loses types a runtime
/// instance can have, and a comparer that stops being built per call from the caller's
/// <see cref="StringComparer"/> -- by hoisting the comparer into the static alongside the type list,
/// for instance. A change that only drops types no runtime instance can ever have (restricting the
/// sweep to concrete types, say) is invisible to these tests, and so is moving the type list from a
/// process-wide cache to a per-instance one: both leave every observable registration identical,
/// which is why neither is claimed as covered.
/// </para>
/// </remarks>
[TestClass]
[TestCategory("UnitTest")]
public class CompareResourcesByIdTests
{
    private static CqlComparers ComparersById(StringComparer idComparer) =>
        new CqlComparers().CompareResourcesById(idComparer);

    /// <summary>
    /// The headline semantics: after opting in, two resources of the same type are equal exactly
    /// when their ids are, regardless of any other differing property.
    /// </summary>
    [TestMethod]
    public void Patients_CompareByIdAlone()
    {
        var comparers = ComparersById(StringComparer.Ordinal);

        var a = new Patient { Id = "p1", Active = true };
        var b = new Patient { Id = "p1", Active = false, BirthDate = "1980-01-01" };
        var c = new Patient { Id = "p2", Active = true };

        // Same id, different content -- equal, because only the id is compared.
        Assert.AreEqual(true, comparers.Equals(a, b, null));
        Assert.AreEqual(0, comparers.Compare(a, b, null));

        Assert.AreEqual(false, comparers.Equals(a, c, null));
        Assert.AreNotEqual(0, comparers.Compare(a, c, null));
    }

    /// <summary>
    /// The registration is not Patient-specific: the sweep covers every <see cref="Resource"/>
    /// descendant in the model assembly, so a second resource type behaves identically.
    /// </summary>
    [TestMethod]
    public void Observations_CompareByIdAlone()
    {
        var comparers = ComparersById(StringComparer.Ordinal);

        var a = new Observation { Id = "o1", Status = ObservationStatus.Final };
        var b = new Observation { Id = "o1", Status = ObservationStatus.Amended };
        var c = new Observation { Id = "o2", Status = ObservationStatus.Final };

        Assert.AreEqual(true, comparers.Equals(a, b, null));
        Assert.AreEqual(false, comparers.Equals(a, c, null));
    }

    /// <summary>
    /// A resource type that is not itself in the model assembly -- and therefore never directly
    /// registered by the sweep -- must still compare by id, resolved by walking up to its
    /// registered base type. This is the part of the behavior that depends on <em>which</em> types
    /// the sweep returns rather than merely on the loop running.
    /// </summary>
    [TestMethod]
    public void ResourceSubtypeOutsideModelAssembly_ComparesByIdViaBaseTypeRegistration()
    {
        var comparers = ComparersById(StringComparer.Ordinal);

        var a = new DerivedPatient { Id = "p1" };
        var b = new DerivedPatient { Id = "p1" };
        var c = new DerivedPatient { Id = "p2" };

        Assert.AreNotSame(a, b);
        Assert.AreEqual(true, comparers.Equals(a, b, null));
        Assert.AreEqual(false, comparers.Equals(a, c, null));
    }

    /// <summary>
    /// The caller's <see cref="StringComparer"/> is what decides id equality -- it is wrapped once
    /// into the single <c>ResourceIdCqlComparer</c> shared by every registered type.
    /// </summary>
    [TestMethod]
    public void SuppliedStringComparer_DecidesIdEquality()
    {
        var lower = new Patient { Id = "abc" };
        var upper = new Patient { Id = "ABC" };

        var ordinal = ComparersById(StringComparer.Ordinal);
        Assert.AreEqual(false, ordinal.Equals(lower, upper, null));

        var ignoreCase = ComparersById(StringComparer.OrdinalIgnoreCase);
        Assert.AreEqual(true, ignoreCase.Equals(lower, upper, null));

        // The chosen comparer applies to every registered resource type, not just Patient.
        Assert.AreEqual(false, ordinal.Equals(new Observation { Id = "abc" }, new Observation { Id = "ABC" }, null));
        Assert.AreEqual(true, ignoreCase.Equals(new Observation { Id = "abc" }, new Observation { Id = "ABC" }, null));
    }

    /// <summary>
    /// Two fresh <c>CqlComparers</c> each opting in -- which is what happens per <c>CqlContext</c>,
    /// i.e. per patient in a batch evaluation. Both must register a complete, independent set:
    /// the type list is shared process-wide, but the comparers built from it are per instance, so
    /// a different <see cref="StringComparer"/> on the second call must not leak into the first.
    /// </summary>
    [TestMethod]
    public void CalledOnSeparateInstances_EachRegistrationIsCompleteAndIndependent()
    {
        var first = ComparersById(StringComparer.Ordinal);
        var second = ComparersById(StringComparer.OrdinalIgnoreCase);
        var third = ComparersById(StringComparer.Ordinal);

        var lower = new Patient { Id = "abc" };
        var upper = new Patient { Id = "ABC" };

        Assert.AreEqual(false, first.Equals(lower, upper, null));
        Assert.AreEqual(true, second.Equals(lower, upper, null));
        Assert.AreEqual(false, third.Equals(lower, upper, null));

        // Same answers for a second resource type, from every instance.
        var o1 = new Observation { Id = "o1" };
        var o2 = new Observation { Id = "o1" };
        Assert.AreEqual(true, first.Equals(o1, o2, null));
        Assert.AreEqual(true, second.Equals(o1, o2, null));
        Assert.AreEqual(true, third.Equals(o1, o2, null));
    }

    /// <summary>
    /// Opting in twice on the same instance replaces the comparers of the types the sweep registers
    /// with ones built from the newly supplied <see cref="StringComparer"/>. This holds for the
    /// registered types themselves; a type that was resolved through its base type instead keeps the
    /// comparer it first resolved to, which
    /// <see cref="CalledTwiceOnSameInstance_KeepsTheComparerATypeAlreadyResolvedThroughItsBaseType"/>
    /// pins.
    /// </summary>
    [TestMethod]
    public void CalledTwiceOnSameInstance_LastRegistrationWinsForTheRegisteredTypes()
    {
        var comparers = new CqlComparers();

        comparers.CompareResourcesById(StringComparer.Ordinal);
        var lower = new Patient { Id = "abc" };
        var upper = new Patient { Id = "ABC" };
        Assert.AreEqual(false, comparers.Equals(lower, upper, null));

        comparers.CompareResourcesById(StringComparer.OrdinalIgnoreCase);
        Assert.AreEqual(true, comparers.Equals(lower, upper, null));

        // Ids that differ by more than case stay unequal under either comparer.
        Assert.AreEqual(false, comparers.Equals(lower, new Patient { Id = "abd" }, null));
    }

    /// <summary>
    /// The counterpart of <see cref="CalledTwiceOnSameInstance_LastRegistrationWinsForTheRegisteredTypes"/>:
    /// a type the sweep never registers resolves through its base type, and that resolution is memoized
    /// onto the type itself. The memoized entry is not replaced, so a later opt-in with a different
    /// <see cref="StringComparer"/> reaches the base type but not the type that already resolved.
    /// Recorded because it makes "last registration wins" true of the registered types only.
    /// </summary>
    [TestMethod]
    public void CalledTwiceOnSameInstance_KeepsTheComparerATypeAlreadyResolvedThroughItsBaseType()
    {
        var comparers = new CqlComparers();
        var lower = new DerivedPatient { Id = "abc" };
        var upper = new DerivedPatient { Id = "ABC" };

        comparers.CompareResourcesById(StringComparer.Ordinal);
        // Resolves DerivedPatient through Patient and memoizes the case-sensitive comparer onto it.
        Assert.AreEqual(false, comparers.Equals(lower, upper, null));

        comparers.CompareResourcesById(StringComparer.OrdinalIgnoreCase);

        Assert.AreEqual(false, comparers.Equals(lower, upper, null));
        // Patient itself is registered by the sweep, so it does pick up the new comparer.
        Assert.AreEqual(true, comparers.Equals(new Patient { Id = "abc" }, new Patient { Id = "ABC" }, null));
    }

    /// <summary>
    /// Equivalence (<c>~</c>) of resources compared by id follows the caller's <see cref="StringComparer"/>
    /// exactly as equality does, rather than the CQL string equivalence that ignores case: the option
    /// defines when two resources are the same resource, for both operators.
    /// </summary>
    [TestMethod]
    public void SuppliedStringComparer_DecidesIdEquivalence()
    {
        var lower = new Patient { Id = "abc" };
        var upper = new Patient { Id = "ABC" };

        var ordinal = ComparersById(StringComparer.Ordinal);
        Assert.IsFalse(ordinal.Equivalent(lower, upper, null));
        Assert.IsFalse(ordinal.Equivalent(new Observation { Id = "abc" }, new Observation { Id = "ABC" }, null));

        var ignoreCase = ComparersById(StringComparer.OrdinalIgnoreCase);
        Assert.IsTrue(ignoreCase.Equivalent(lower, upper, null));
        Assert.IsTrue(ignoreCase.Equivalent(new Observation { Id = "abc" }, new Observation { Id = "ABC" }, null));

        // Ids that differ by more than case are not equivalent under either comparer.
        Assert.IsFalse(ignoreCase.Equivalent(lower, new Patient { Id = "abd" }, null));
    }

    /// <summary>
    /// A resource type the sweep never registers is equivalent by id through its registered base type,
    /// exactly as it is equal through it, on a fresh comparer that has not resolved the type before.
    /// </summary>
    [TestMethod]
    public void ResourceSubtypeOutsideModelAssembly_IsEquivalentByIdViaBaseTypeRegistration()
    {
        var comparers = ComparersById(StringComparer.Ordinal);

        // Differing content, so only the id can make them equivalent.
        var a = new DerivedPatient { Id = "p1", Active = true };
        var b = new DerivedPatient { Id = "p1", Active = false };

        Assert.IsTrue(comparers.Equivalent(a, b, null));
        Assert.IsFalse(comparers.Equivalent(a, new DerivedPatient { Id = "P1" }, null));
    }

    /// <summary>
    /// Resources of different types are never equal or equivalent, even when their ids are the same, and have no
    /// order: comparing by id stands in for comparing every element, which differs between resource types.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ResourcesOfDifferentTypes_WithTheSameId_AreUnequalAndUnordered(bool ignoreCase)
    {
        var comparers = ComparersById(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        Resource encounter = new Encounter { Id = "1" };
        Resource observation = new Observation { Id = "1" };

        foreach (var (x, y) in new[] { (encounter, observation), (observation, encounter) })
        {
            Assert.AreEqual(false, comparers.Equals(x, y, null));
            Assert.IsFalse(comparers.Equivalent(x, y, null));
            Assert.IsNull(comparers.Compare(x, y, null));
        }

        // Resources of one type still compare by id alone.
        Assert.AreEqual(true, comparers.Equals(encounter, new Encounter { Id = "1", Status = Encounter.EncounterStatus.Finished }, null));
    }

    /// <summary>
    /// The resource comparer used on its own, without the dispatcher that first asks whether it can compare the
    /// pair, still treats resources of different types as different resources.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ResourceIdComparer_UsedDirectly_TreatsResourcesOfDifferentTypesAsDifferent(bool ignoreCase)
    {
        ICqlComparer<Resource> comparer = new ResourceIdCqlComparer(
            new StringCqlComparer(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal));

        Resource encounter = new Encounter { Id = "1" };
        Resource observation = new Observation { Id = "1" };

        foreach (var (x, y) in new[] { (encounter, observation), (observation, encounter) })
        {
            Assert.AreEqual(false, comparer.Equals(x, y, null));
            Assert.IsFalse(comparer.Equivalent(x, y, null));
            Assert.IsNull(comparer.Compare(x, y, null));
        }

        Assert.AreEqual(true, comparer.Equals(encounter, new Encounter { Id = "1" }, null));
        Assert.AreEqual(0, comparer.Compare(encounter, new Encounter { Id = "1" }, null));
    }

    /// <summary>
    /// The default options of <see cref="FhirCqlContext.ForBundle"/> compare resources by id; lists of resources of
    /// different types that share an id hold no resource in common.
    /// </summary>
    [TestMethod]
    public void ListOperators_OnResourcesOfDifferentTypesWithTheSameId_TreatThemAsDifferentResources()
    {
        var operators = FhirCqlContext.ForBundle(new Bundle()).Operators;

        Resource encounter = new Encounter { Id = "1" };
        Resource observation = new Observation { Id = "1" };
        Resource[] encounters = [encounter];
        Resource[] observations = [observation];

        Assert.AreEqual(0, operators.Intersect(encounters, observations)!.Count());
        Assert.AreEqual(2, operators.Union(encounters, observations)!.Count());
        CollectionAssert.AreEqual(encounters, operators.Except(encounters, observations)!.ToArray());
        Assert.AreEqual(false, operators.In(encounter, observations));
        Assert.AreEqual(2, operators.Distinct<Resource>([encounter, observation])!.Count());
        Assert.AreEqual(false, operators.Equal(encounter, observation));
        Assert.AreEqual(false, operators.Equivalent(encounter, observation));

        // An Encounter of the same id is still the same resource.
        Assert.AreEqual(1, operators.Intersect(encounters, [new Encounter { Id = "1" }])!.Count());
    }

    /// <summary>
    /// Defined in the test assembly, so the model-assembly sweep can never see it directly.
    /// </summary>
    private sealed class DerivedPatient : Patient;
}
