/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable disable

using Hl7.Cql.Comparers;
using Hl7.Cql.Conversion;
using Hl7.Cql.Primitives;
using M = global::Fhir.Metrics;

namespace CoreTests
{
    [TestClass]
    public class UcumTests
    {
        private static readonly M.IMetricService Service = MetricServiceQuantityExtensions.Default;

        [TestMethod]
        public void NormalizesPrefixes()
        {
            Service.Canonicalize(3.14M, "kg").Should().Be(3.14M * 1000.0M);
            Service.Canonicalize(2.5M, "h").Should().Be(2.5M * 60.0M * 60.0M);
        }

        [TestMethod]
        public void ConvertsUnits()
        {
            var q = new CqlQuantity(3.14M, "kg");
            var converted = Service.ConvertTo(q, "g");
            converted.unit.Should().Be("g");
            converted.value.Should().Be(3.14M * 1000.0M);
        }

        #region Calendar Duration Unit Conversions (FHIR simplification)

        [DataTestMethod]
        [DataRow("year", "a")]
        [DataRow("month", "mo")]
        [DataRow("week", "wk")]
        [DataRow("day", "d")]
        [DataRow("hour", "h")]
        [DataRow("minute", "min")]
        [DataRow("second", "s")]
        [DataRow("millisecond", "ms")]
        public void ConvertCalendarDuration_CqlToUcum(string cqlUnit, string ucumUnit)
        {
            var q = new CqlQuantity(1m, cqlUnit);
            var converted = Service.ConvertTo(q, ucumUnit);
            converted.Should().NotBeNull();
            converted!.value.Should().Be(1m);
            converted.unit.Should().Be(ucumUnit);
        }

        [TestMethod]
        public void ConvertInvalidCalendarDuration_ReturnsFalse()
        {
            // A calendar duration of weeks or below converts only to the UCUM unit it stands for.
            var q = new CqlQuantity(1m, "day");
            Service.ConvertTo(q, "hour").Should().BeNull();

            // UCUM units are case-sensitive: 'S' is the siemens.
            Service.ConvertTo(new CqlQuantity(1m, "second"), "S").Should().BeNull();
        }

        #endregion

        #region Plural Calendar Duration Unit Conversions

        [DataTestMethod]
        [DataRow("years", "a")]
        [DataRow("months", "mo")]
        [DataRow("weeks", "wk")]
        [DataRow("days", "d")]
        [DataRow("hours", "h")]
        [DataRow("minutes", "min")]
        [DataRow("seconds", "s")]
        [DataRow("milliseconds", "ms")]
        public void ConvertCalendarDuration_PluralCqlToUcum(string cqlUnit, string ucumUnit)
        {
            var q = new CqlQuantity(5m, cqlUnit);
            var converted = Service.ConvertTo(q, ucumUnit);
            converted.Should().NotBeNull();
            converted!.value.Should().Be(5m);
            converted.unit.Should().Be(ucumUnit);
        }

        [DataTestMethod]
        [DataRow("years", "a")]
        [DataRow("months", "mo")]
        [DataRow("weeks", "wk")]
        [DataRow("days", "d")]
        [DataRow("hours", "h")]
        [DataRow("minutes", "min")]
        [DataRow("seconds", "s")]
        [DataRow("milliseconds", "ms")]
        public void CalendarDuration_PluralForm_IsAUcumDuration(string pluralUnit, string ucumUnit)
        {
            CalendarDurations.ToUcumUnit(pluralUnit).Should().Be(ucumUnit);
            Service.AreCommensurable(CalendarDurations.ToUcumUnit(pluralUnit), "s").Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow("week", "weeks")]
        [DataRow("day", "days")]
        [DataRow("hour", "hours")]
        [DataRow("month", "months")]
        [DataRow("year", "years")]
        public void CalendarDuration_SingularAndPlural_AreEqual(string singular, string plural)
        {
            var q1 = new CqlQuantity(7m, singular);
            var q2 = new CqlQuantity(7m, plural);

            var comparers = new CqlComparers(Service);
            comparers.Equals(q1, q2, null).Should().BeTrue();
            comparers.GetHashCode(q1).Should().Be(comparers.GetHashCode(q2));
        }

        [TestMethod]
        public void ConvertCalendarDuration_PreservesDecimalPrecision_Plural()
        {
            var q = new CqlQuantity(37.5m, "weeks");
            var converted = Service.ConvertTo(q, "wk");
            converted.Should().NotBeNull();
            converted!.value.Should().Be(37.5m);
            converted.unit.Should().Be("wk");
        }

        #endregion
    }
}
