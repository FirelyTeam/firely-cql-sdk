/*
 * Copyright (c) 2023, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Exceptions;
using Hl7.Cql.Comparers;
using Hl7.Cql.Primitives;
using Hl7.Fhir.Model;

namespace Hl7.Cql.Fhir.Comparers;

/// <summary>
/// This comparer enabled comparison between <see cref="CodeableConcept"/> and <see cref="CqlCode"/>,
/// by comparing the latter to the single <see cref="CodeableConcept.Coding"/>.
/// </summary>
/// <remarks>
/// <para>This comparer must be registered against <see cref="CodeableConcept"/>.</para>
/// <para>Two <see cref="CodeableConcept"/> values of which one does not have exactly one coding are compared by all
/// their elements, as any other FHIR element is.</para>
/// </remarks>
internal class CodeableConceptVsCqlCodeComparer(ICqlComparer<Base> elementComparer) : CqlComparerWrapper<object /*CodeableConcept or CqlCode*/, CqlCode>(
    CqlCodeCqlComparer.OrdinalIgnoreCase,
    outer => outer switch
    {
        CodeableConcept { Coding: [{ } coding] } => new CqlCode(coding.Code, coding.System, coding.Version, coding.Display),
        CqlCode c                                => c,
        _                                        => throw new CouldNotConvertInstanceToTargetType(outer, typeof(CqlCode)).ToException(),
    })
{
    private static bool HasOneCoding(CodeableConcept concept) =>
        concept.Coding is [not null];

    private static bool AreComparedByElements(
        object x,
        object y,
        [NotNullWhen(true)] out CodeableConcept? xConcept,
        [NotNullWhen(true)] out CodeableConcept? yConcept)
    {
        xConcept = x as CodeableConcept;
        yConcept = y as CodeableConcept;
        return xConcept is not null
               && yConcept is not null
               && !(HasOneCoding(xConcept) && HasOneCoding(yConcept));
    }

    /// <summary>
    /// A <see cref="CodeableConcept"/> compares with a <see cref="CodeableConcept"/> and with a
    /// <see cref="CqlCode"/>. It is unequal to a value of any other type, such as the <see cref="ResourceReference"/>
    /// that a choice element can hold in its place.
    /// </summary>
    protected override bool CanCompare(
        object x,
        object y) =>
        x is CodeableConcept or CqlCode && y is CodeableConcept or CqlCode;

    protected override int? CompareValues(
        object x,
        object y,
        string? precision) =>
        AreComparedByElements(x, y, out var xConcept, out var yConcept)
            ? elementComparer.Compare(xConcept, yConcept, precision)
            : base.CompareValues(x, y, precision);

    protected override bool? EqualsValues(
        object x,
        object y,
        string? precision) =>
        AreComparedByElements(x, y, out var xConcept, out var yConcept)
            ? elementComparer.Equals(xConcept, yConcept, precision)
            : base.EqualsValues(x, y, precision);

    protected override bool EquivalentValues(
        object x,
        object y,
        string? precision) =>
        AreComparedByElements(x, y, out var xConcept, out var yConcept)
            ? elementComparer.Equivalent(xConcept, yConcept, precision)
            : base.EquivalentValues(x, y, precision);

    protected override int GetHashCodeValue(object value) =>
        value is CodeableConcept concept && !HasOneCoding(concept)
            ? elementComparer.GetHashCode(concept)
            : base.GetHashCodeValue(value);
}
