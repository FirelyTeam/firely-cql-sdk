/*
 * Copyright (c) 2023, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Fhir.Metrics;
using Hl7.Cql.Abstractions;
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

            // Fast built-in method failed, call the slower UCUM library
            if (new CqlQuantity(value, fromUnit).TryConvert(toUnit, MetricService, out var quantity))
            {
                converted = quantity!.value!.Value;
                return true;
            }

            // The metric service can refuse a conversion between the default unit '1' and another
            // dimensionless unit such as '%', while it converts the same quantity with the unit left empty.
            if ((fromUnit == UCUMUnits.Default || toUnit == UCUMUnits.Default)
                && new CqlQuantity(value, EmptyWhenDefault(fromUnit)).TryConvert(EmptyWhenDefault(toUnit), MetricService, out quantity))
            {
                converted = quantity!.value!.Value;
                return true;
            }

            converted = default;
            return false;

            static string EmptyWhenDefault(string unit) => unit == UCUMUnits.Default ? string.Empty : unit;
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
