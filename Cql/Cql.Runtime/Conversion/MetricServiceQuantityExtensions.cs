/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Fhir.Metrics;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Conversion;

/// <summary>
/// An operation of <see cref="IMetricService"/> on two quantities, such as <see cref="MetricServiceExtensions.TryAdd"/>.
/// </summary>
internal delegate bool MetricServiceOperation(
    IMetricService service,
    (decimal value, string unit, string? codesystem) left,
    (decimal value, string unit, string? codesystem) right,
    [NotNullWhen(true)] out (decimal value, string unit, string? codesystem)? result);

/// <summary>
/// Passes a <see cref="CqlQuantity"/> to an <see cref="IMetricService"/>, which does all UCUM arithmetic.
/// </summary>
/// <remarks>
/// These methods add only what CQL defines and UCUM does not: the calendar duration keywords
/// (<see cref="CalendarDurations"/>) and the default unit <c>'1'</c> of a quantity without a unit.
/// </remarks>
internal static class MetricServiceQuantityExtensions
{
    private const string UcumSystemUrl = "http://unitsofmeasure.org";

    /// <summary>
    /// The metric service that is used when no other one is injected.
    /// </summary>
    internal static IMetricService Default => FhirMetricService.Instance.Value;

    /// <summary>
    /// The unit of <paramref name="quantity"/>, where a quantity without a unit has the default unit.
    /// </summary>
    /// <remarks>
    /// CQL 1.5.3, Logical Specification, Equal: "When a quantity has no units specified, it is treated as a quantity
    /// with the default unit ('1')."
    /// </remarks>
    internal static string UnitOrDefault(this CqlQuantity quantity) => quantity.unit ?? UCUMUnits.Default;

    private static (decimal, string, string?) Ucum(decimal value, string ucumUnit) => (value, ucumUnit, UcumSystemUrl);

    /// <summary>
    /// Compares two values in UCUM units.
    /// </summary>
    /// <returns>The order of the two, or <see langword="null"/> when they cannot be compared.</returns>
    internal static int? Compare(this IMetricService service, decimal left, string leftUcumUnit, decimal right, string rightUcumUnit) =>
        MetricServiceExtensions.TryCompare(service, Ucum(left, leftUcumUnit), Ucum(right, rightUcumUnit), out var result) ? result : null;

    /// <summary>
    /// Converts a value from one UCUM unit to another.
    /// </summary>
    /// <returns>The converted value, or <see langword="null"/> when it cannot be converted.</returns>
    internal static decimal? Convert(this IMetricService service, decimal value, string fromUcumUnit, string toUcumUnit) =>
        MetricServiceExtensions.TryConvertTo(service, Ucum(value, fromUcumUnit), toUcumUnit, out var result) ? result.Value.value : null;

    /// <summary>
    /// Expresses a value in the base units of its UCUM unit.
    /// </summary>
    /// <returns>The value in base units, or <see langword="null"/> when it has none.</returns>
    internal static decimal? Canonicalize(this IMetricService service, decimal value, string ucumUnit) =>
        MetricServiceExtensions.TryCanonicalize(service, Ucum(value, ucumUnit), out var result) ? result.Value.value : null;

    /// <summary>
    /// Gets a hash code that is the same for two quantities that <see cref="Compare"/> finds equal.
    /// </summary>
    /// <returns>The hash code, or <see langword="null"/> when the unit is not a valid UCUM unit.</returns>
    internal static int? GetHashCode(this IMetricService service, decimal value, string ucumUnit) =>
        MetricServiceExtensions.TryGetHashCode(service, Ucum(value, ucumUnit), out var result) ? result : null;

    /// <summary>
    /// Converts a quantity to another unit, which is a UCUM unit or a calendar duration keyword.
    /// </summary>
    /// <returns>The converted quantity, or <see langword="null"/> when it cannot be converted.</returns>
    internal static CqlQuantity? ConvertTo(this IMetricService service, CqlQuantity quantity, string unit) =>
        quantity.value is { } value
        && CalendarDurations.TryGetConvertibleUnits(quantity.UnitOrDefault(), unit, out var ucumUnits)
        && service.Convert(value, ucumUnits.From, ucumUnits.To) is { } converted
            ? new CqlQuantity(converted, unit)
            : null;

    /// <summary>
    /// Calculates with two quantities.
    /// </summary>
    /// <remarks>
    /// A calendar duration keyword is not a UCUM unit. It calculates only with the same duration and with a plain
    /// number, and only when the result is in that duration or a plain number.
    /// </remarks>
    /// <param name="service">The service that calculates.</param>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="operation">The operation of the service.</param>
    /// <param name="requiresSameDimension">Whether the operation is defined only for units of the same dimension.</param>
    /// <param name="isUnrepresentable">
    /// Whether there is no result although the units allow the operation, which means that the result cannot be represented.
    /// </param>
    /// <returns>The result as the service gives it, or <see langword="null"/> when it gives none.</returns>
    internal static CqlQuantity? Calculate(
        this IMetricService service,
        CqlQuantity left,
        CqlQuantity right,
        MetricServiceOperation operation,
        bool requiresSameDimension,
        out bool isUnrepresentable)
    {
        isUnrepresentable = false;
        if (left.value is not { } leftValue || right.value is not { } rightValue)
            return null;

        var (leftUnit, rightUnit) = (left.UnitOrDefault(), right.UnitOrDefault());
        var keyword = CalendarKeyword(leftUnit, rightUnit);
        if (keyword is not null)
            (leftUnit, rightUnit) = (CalendarDurations.ToUcumUnit(leftUnit), CalendarDurations.ToUcumUnit(rightUnit));

        if (!operation(service, Ucum(leftValue, leftUnit), Ucum(rightValue, rightUnit), out var result))
        {
            isUnrepresentable = requiresSameDimension
                ? service.AreCommensurable(leftUnit, rightUnit)
                : service.IsValidUnit(leftUnit) && service.IsValidUnit(rightUnit);
            return null;
        }

        var (value, unit, _) = result.Value;
        if (keyword is null || unit == UCUMUnits.Default)
            return new CqlQuantity(value, unit);
        return unit == CalendarDurations.ToUcumUnit(keyword) ? new CqlQuantity(value, keyword) : null;
    }

    // The keyword to write the result in, when both units are the same calendar duration or one of them is '1'.
    private static string? CalendarKeyword(string leftUnit, string rightUnit) =>
        CalendarDurations.AreSame(leftUnit, rightUnit) ? leftUnit
        : rightUnit == UCUMUnits.Default && CalendarDurations.IsKeyword(leftUnit) ? leftUnit
        : leftUnit == UCUMUnits.Default && CalendarDurations.IsKeyword(rightUnit) ? rightUnit
        : null;
}
