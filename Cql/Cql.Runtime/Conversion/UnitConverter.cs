/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Fhir.Metrics;
using Hl7.Cql.Abstractions;
using Hl7.Cql.Comparers;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Conversion
{
    /// <summary>
    /// Provides a base implementation of <see cref="IUnitConverter"/>.
    /// </summary>
    internal class UnitConverter : IUnitConverter
    {
        public static IUnitConverter Default { get; } = new UnitConverter();

        private readonly object SyncRoot = new();
        private IDictionary<string, IDictionary<string, Func<decimal, decimal>>> Conversions { get; } = new Dictionary<string, IDictionary<string, Func<decimal, decimal>>>();
        private IMetricService MetricService { get; }
        private decimal Self(decimal d) => d;

        /// <summary>
        /// Gets a function that converts a quantity value from <paramref name="fromUnits"/> to <paramref name="toUnits"/>.
        /// </summary>
        /// <param name="fromUnits">The source units.</param>
        /// <param name="toUnits">The desired units.</param>
        /// <returns>The value conversion function.</returns>
        public Func<decimal, decimal>? ConversionFunctionFor(string fromUnits, string toUnits)
        {
            lock (SyncRoot)
            {
                if (string.Equals(fromUnits, toUnits, StringComparison.Ordinal))
                    return Self;
                if (Conversions.TryGetValue(fromUnits, out var fromDictionary))
                {
                    if (fromDictionary.TryGetValue(toUnits, out var function))
                        return function;
                }
            }
            return null;
        }

        /// <summary>
        /// Defines a conversion function from <paramref name="fromUnits"/> to <paramref name="toUnits"/>.
        /// </summary>
        /// <param name="fromUnits">The source units.</param>
        /// <param name="toUnits">The desired units.</param>
        /// <param name="function">The value conversion function.</param>
        public void UseConversion(string fromUnits, string toUnits, Func<decimal, decimal> function)
        {
            lock (SyncRoot)
            {
                if (!Conversions.TryGetValue(fromUnits, out var fromDictionary))
                {
                    fromDictionary = new Dictionary<string, Func<decimal, decimal>>();
                    Conversions.Add(fromUnits, fromDictionary);
                }
                fromDictionary[toUnits] = function;
            }
        }

        /// <summary>
        /// Performs the conversion using <see cref="ConversionFunctionFor(string, string)"/>, falling back to the UCUM
        /// metric service.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <param name="fromUnit">The source unit.</param>
        /// <param name="toUnit">The desired unit.</param>
        /// <param name="converted">The converted value.</param>
        /// <returns>
        /// <see langword="true"/> if a conversion from <paramref name="fromUnit"/> to <paramref name="toUnit"/> is
        /// available, either added via <see cref="UseConversion(string, string, Func{decimal, decimal})"/> or provided by
        /// the metric service; otherwise, <see langword="false"/>.
        /// </returns>
        private bool TryChangeUnits(decimal value, string fromUnit, string toUnit, out decimal converted)
        {
            if (ConversionFunctionFor(fromUnit, toUnit) is { } function)
            {
                converted = function(value);
                return true;
            }

            // An arbitrary unit such as '[IU]' is commensurable with no other unit, so it converts only to a
            // unit with the same arbitrary unit in it. The comparer of quantities decides the same way.
            if (!CqlComparers.HaveTheSameArbitraryUnits(fromUnit, toUnit))
            {
                converted = default;
                return false;
            }

            // A calendar year or month has no definite length, so it converts to no UCUM unit, and no UCUM
            // unit converts to it. The comparer of quantities decides the same way.
            if (UcumConversionExtensions.IsCalendarYearOrMonthAgainstUcumUnit(fromUnit, toUnit))
            {
                converted = default;
                return false;
            }

            // Between calendar duration keywords, a year is 12 months and 365 days, and a month is 30 days.
            if (UcumConversionExtensions.TryConvertCalendarYearOrMonth(value, fromUnit, toUnit, MetricService, out converted) is { } calendarResult)
                return calendarResult;

            fromUnit = DefaultWhenOnlyAnnotated(fromUnit);
            toUnit = DefaultWhenOnlyAnnotated(toUnit);

            // A conversion to or from the default unit scales the value by the ratio of the canonical forms.
            // The metric service refuses some of these, such as '1' to '%', and takes the others through the
            // canonical unit and back, which leaves a rounding difference. A unit of the same size as the
            // default unit, such as 'mol/mol', keeps the value as it is.
            if ((fromUnit == UCUMUnits.Default || toUnit == UCUMUnits.Default)
                && TryGetRatio(fromUnit, toUnit, out var ratio))
            {
                converted = Math.Abs(ratio - 1m) < 0.000000000001m
                    ? value
                    : value * RoundToSignificantDigits(ratio, 12);
                return true;
            }

            // Fast built-in method failed, call the slower UCUM library
            if (new CqlQuantity(value, fromUnit).TryConvert(toUnit, MetricService, out var quantity))
            {
                converted = quantity!.value!.Value;
                return true;
            }

            converted = default;
            return false;
        }

        /// <summary>
        /// The default unit for a unit that is a slash and annotations only, such as <c>'/{hpf}'</c>: one
        /// divided by the unity. The metric service has no conversion for that spelling.
        /// </summary>
        private static string DefaultWhenOnlyAnnotated(string unit)
        {
            if (unit.Length < 2 || unit[0] != '/')
                return unit;

            var position = 1;
            while (position < unit.Length && unit[position] == '{')
            {
                var end = unit.IndexOf('}', position);
                if (end < 0)
                    return unit;
                position = end + 1;
            }

            return position == unit.Length ? UCUMUnits.Default : unit;
        }

        /// <summary>
        /// Rounds <paramref name="value"/> to <paramref name="digits"/> significant digits, which takes the
        /// rounding difference of the canonical forms out of a ratio.
        /// </summary>
        private static decimal RoundToSignificantDigits(decimal value, int digits)
        {
            if (value == 0)
                return value;
            var decimals = digits - 1 - (int)Math.Floor(Math.Log10((double)Math.Abs(value)));
            return decimals is >= 0 and <= 28 ? Math.Round(value, decimals) : value;
        }

        /// <summary>
        /// How many of <paramref name="toUnit"/> one of <paramref name="fromUnit"/> is, when both have a
        /// canonical form of the same dimension.
        /// </summary>
        private bool TryGetRatio(string fromUnit, string toUnit, out decimal ratio)
        {
            ratio = 1m;
            if (fromUnit == toUnit)
                return true;
            if (!new CqlQuantity(1m, fromUnit).TryCanonicalize(MetricService, out var from)
                || !new CqlQuantity(1m, toUnit).TryCanonicalize(MetricService, out var to)
                || to!.value is not { } toSize || toSize == 0
                || CqlComparers.CanonicalUnitWithoutUnity(from!.unit!) != CqlComparers.CanonicalUnitWithoutUnity(to.unit!))
                return false;

            ratio = from.value!.Value / toSize;
            return true;
        }

        /// <summary>
        /// Performs the conversion using <see cref="ConversionFunctionFor(string, string)"/>, falling back to the UCUM
        /// metric service.
        /// </summary>
        /// <param name="source">The quantity to convert.</param>
        /// <param name="ucumUnits">The desired units.</param>
        /// <returns>
        /// The converted quantity, or <see langword="null"/> when the source has no value, no conversion to
        /// <paramref name="ucumUnits"/> is available or the converted value cannot be represented.
        /// </returns>
        public CqlQuantity? ChangeUnits(CqlQuantity source, string ucumUnits)
        {
            if (source == null || source.value == null)
                return null;

            string fromUnit = source.unit ?? UCUMUnits.Default;

            decimal newValue;
            try
            {
                if (!TryChangeUnits(source.value.Value, fromUnit, ucumUnits, out newValue))
                    return null;
            }
            catch (Exception e) when (e is OverflowException or DivideByZeroException)
            {
                // A conversion function scales the value by the ratio of the units. The result can leave the range
                // of Decimal, and a ratio too small for Decimal is zero; such a value cannot be represented.
                return null;
            }

            // A ratio of the units too small for Decimal turns a value into zero.
            if (newValue == 0 && source.value.Value != 0)
                return null;

            var newQuantity = new CqlQuantity(newValue, ucumUnits);
            return newQuantity;
        }

        /// <summary>
        /// Creates an instance.
        /// </summary>
        /// <param name="metricService">
        /// The <see cref="IMetricService"/> to use for UCUM unit conversions, or <see langword="null"/> to use the default service.
        /// </param>
        public UnitConverter(IMetricService? metricService = null)
        {
            MetricService = metricService ?? UcumConversionExtensions.Default;
            InitialzeDateConversions();
            InitializeLengthUnits();
        }

        private void InitialzeDateConversions()
        {
            var year = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Day, (decimal value) => value * ConversionConstants.DaysPerYear },
                {  UCUMUnits.Month, (decimal value) => value * 12m },
                {  UCUMUnits.Week, (decimal value) => (value* ConversionConstants.DaysPerYear) * 0.14285714285m /* 1/7 */ },
            };
            Conversions.Add(UCUMUnits.Year, year);

            var month = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Day, (decimal value) => value * ConversionConstants.DaysPerMonth },
                {  UCUMUnits.Year, (decimal value) => value / 12m },
                {  UCUMUnits.Week, (decimal value) => (value * ConversionConstants.DaysPerMonth) * 0.14285714285m /* 1/7 */ },
            };
            Conversions.Add(UCUMUnits.Month, month);

            var day = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Month, (decimal value) => value * ConversionConstants.MonthsPerDay },
                {  UCUMUnits.Year, (decimal value) => value * ConversionConstants.YearsPerDay },
                {  UCUMUnits.Week, (decimal value) => value * 0.14285714285m /* 1/7 */ },
            };
            Conversions.Add(UCUMUnits.Day, day);

            var week = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Day, (decimal value) => value * 7m },
                {  UCUMUnits.Month, (decimal value) => value * 7m * ConversionConstants.MonthsPerDay },
                {  UCUMUnits.Year, (decimal value) => value * 7m * ConversionConstants.YearsPerDay },
            };
            Conversions.Add(UCUMUnits.Week, week);

        }
        private void InitializeLengthUnits()
        {
            var inches = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Foot, (value) => value * ConversionConstants.FeetPerInch },
                {  UCUMUnits.Yard, (value) => value * ConversionConstants.YardsPerInch },
                {  UCUMUnits.Centimeter, (value) => value * ConversionConstants.CentimetersPerInch },
            };
            Conversions.Add(UCUMUnits.Inch, inches);

            var feet = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Inch, (value) => value * ConversionConstants.InchesPerFoot },
                {  UCUMUnits.Yard, (value) =>  value * ConversionConstants.InchesPerFoot * ConversionConstants.YardsPerInch },
                {  UCUMUnits.Centimeter, (value) => value * ConversionConstants.InchesPerFoot * ConversionConstants.CentimetersPerInch },
            };
            Conversions.Add(UCUMUnits.Foot, feet);

            var yards = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Inch, (value) => value * ConversionConstants.InchesPerYard },
                {  UCUMUnits.Foot, (value) =>  value * ConversionConstants.InchesPerYard * ConversionConstants.FeetPerInch },
                {  UCUMUnits.Centimeter, (value) => value * ConversionConstants.InchesPerYard * ConversionConstants.CentimetersPerInch },
            };
            Conversions.Add(UCUMUnits.Yard, yards);

            var meters = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Centimeter, (value) => value * 100m },
            };
            Conversions.Add(UCUMUnits.Meter, meters);

            var centimeters = new Dictionary<string, Func<decimal, decimal>>
            {
                {  UCUMUnits.Meter, (value) => value * 0.01m },
                {  UCUMUnits.Inch, (value) => value * ConversionConstants.InchesPerCentimeter },

            };
            Conversions.Add(UCUMUnits.Centimeter, centimeters);
        }



    }
}
