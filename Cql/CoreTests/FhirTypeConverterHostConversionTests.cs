/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

#nullable enable

using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;
using Hl7.Fhir.Model;
using M = Hl7.Fhir.Model;

namespace CoreTests
{
    using TypeConverter = Hl7.Cql.Conversion.TypeConverter;

    [TestClass]
    [TestCategory("UnitTest")]
    public class FhirTypeConverterHostConversionTests
    {
        internal static readonly TypeConverter FhirTypeConverter =
            Hl7.Cql.Fhir.FhirTypeConverter.Create(ModelInfo.ModelInspector);

        [TestMethod]
        public void ConvertCqlIntervalOfDateTime_Period_StepsExclusiveBoundariesInward()
        {
            // A FHIR Period is inclusive on both ends, so Interval(@2026-01-01T00:00:00.000Z, @2026-07-01T00:00:00.000Z)
            // with both boundaries exclusive covers the first millisecond after the low and the last millisecond
            // before the high.
            var low = new CqlDateTime(2026, 1, 1, 0, 0, 0, 0, 0, 0);
            var high = new CqlDateTime(2026, 7, 1, 0, 0, 0, 0, 0, 0);
            var interval = new CqlInterval<CqlDateTime>(low, high, lowClosed: false, highClosed: false);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("2026-01-01T00:00:00.001Z", converted.Start);
            Assert.AreEqual("2026-06-30T23:59:59.999Z", converted.End);
            AssertValidFhirDateTimeBoundaries(converted);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfDateTime_Period_KeepsClosedBoundaries()
        {
            var low = new CqlDateTime(2026, 1, 1, 0, 0, 0, 0, 0, 0);
            var high = new CqlDateTime(2026, 7, 1, 0, 0, 0, 0, 0, 0);
            var interval = new CqlInterval<CqlDateTime>(low, high, lowClosed: true, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("2026-01-01T00:00:00.000Z", converted.Start);
            Assert.AreEqual("2026-07-01T00:00:00.000Z", converted.End);
            AssertValidFhirDateTimeBoundaries(converted);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfDate_Period_StepsExclusiveHighToPreviousDay()
        {
            var low = new CqlDate(2026, 1, 1);
            var high = new CqlDate(2027, 1, 1);
            var interval = new CqlInterval<CqlDate>(low, high, lowClosed: true, highClosed: false);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("2026-01-01", converted.Start);
            Assert.AreEqual("2026-12-31", converted.End);
            AssertValidFhirDateBoundaries(converted);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfDateTime_Period_ExclusiveBoundaryAtTypeExtremum_IsEmittedUnstepped()
        {
            // The successor of the maximum DateTime and the predecessor of the minimum are not
            // representable, so there is no inclusive equivalent to emit: the boundary is emitted as it
            // stands rather than dereferencing a null step or dropping the boundary altogether (which
            // would read as an unbounded Period).
            var interval = new CqlInterval<CqlDateTime>(CqlDateTime.MaxValue, CqlDateTime.MaxValue, lowClosed: false, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("9999-12-31T23:59:59.999Z", converted.Start);
            AssertValidFhirDateTimeBoundaries(converted);

            var atMinimum = new CqlInterval<CqlDateTime>(CqlDateTime.MinValue, CqlDateTime.MinValue, lowClosed: true, highClosed: false);

            var convertedAtMinimum = FhirTypeConverter.Convert<Period>(atMinimum);

            Assert.IsNotNull(convertedAtMinimum);
            Assert.AreEqual("0001-01-01T00:00:00.000Z", convertedAtMinimum.End);
            AssertValidFhirDateTimeBoundaries(convertedAtMinimum);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfDate_Period_ExclusiveBoundaryAtTypeExtremum_IsEmittedUnstepped()
        {
            var interval = new CqlInterval<CqlDate>(CqlDate.MaxValue, CqlDate.MaxValue, lowClosed: false, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("9999-12-31", converted.Start);
            AssertValidFhirDateBoundaries(converted);

            var atMinimum = new CqlInterval<CqlDate>(CqlDate.MinValue, CqlDate.MinValue, lowClosed: true, highClosed: false);

            var convertedAtMinimum = FhirTypeConverter.Convert<Period>(atMinimum);

            Assert.IsNotNull(convertedAtMinimum);
            Assert.AreEqual("0001-01-01", convertedAtMinimum.End);
            AssertValidFhirDateBoundaries(convertedAtMinimum);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfDate_Period_ExclusiveYearPrecisionBoundaryAtTypeExtremum_IsEmittedUnstepped()
        {
            // The step is one unit of the boundary's own precision, so a year-precision @9999 overflows
            // just as a fully specified @9999-12-31 does.
            var interval = new CqlInterval<CqlDate>(new CqlDate(9999, null, null), new CqlDate(9999, null, null), lowClosed: false, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("9999", converted.Start);
            AssertValidFhirDateBoundaries(converted);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfTime_Period_ExclusiveBoundaryAtTypeExtremum_IsEmittedUnstepped()
        {
            // A CqlTime step neither overflows nor returns null: the successor of @T23:59:59.999 wraps to
            // the start of the day and the predecessor of @T00:00:00.000 yields negative components, so
            // both are rejected and the boundary is emitted as it stands.
            var interval = new CqlInterval<CqlTime>(CqlTime.MaxValue, CqlTime.MaxValue, lowClosed: false, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("0001-01-01T23:59:59.999Z", converted.Start);
            AssertValidFhirDateTimeBoundaries(converted);

            var atMinimum = new CqlInterval<CqlTime>(CqlTime.MinValue, CqlTime.MinValue, lowClosed: true, highClosed: false);

            var convertedAtMinimum = FhirTypeConverter.Convert<Period>(atMinimum);

            Assert.IsNotNull(convertedAtMinimum);
            Assert.AreEqual("0001-01-01T00:00:00.000Z", convertedAtMinimum.End);
            AssertValidFhirDateTimeBoundaries(convertedAtMinimum);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfTime_Period_ExclusiveHourPrecisionBoundaryAtTypeExtremum_IsEmittedUnstepped()
        {
            // @T23 steps by an hour and @T00 by an hour, so both wrap at hour precision too.
            var interval = new CqlInterval<CqlTime>(new CqlTime(23, null, null, null, null, null), new CqlTime(0, null, null, null, null, null), lowClosed: false, highClosed: false);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("0001-01-01T23:00:00Z", converted.Start);
            Assert.AreEqual("0001-01-01T00:00:00Z", converted.End);
            AssertValidFhirDateTimeBoundaries(converted);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfTime_Period_StepsExclusiveBoundariesInward()
        {
            var interval = new CqlInterval<CqlTime>(new CqlTime(10, 30, 0, 0, 0, 0), new CqlTime(16, 45, 15, 123, 0, 0), lowClosed: false, highClosed: false);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("0001-01-01T10:30:00.001Z", converted.Start);
            Assert.AreEqual("0001-01-01T16:45:15.122Z", converted.End);
            AssertValidFhirDateTimeBoundaries(converted);
        }

        private static void AssertValidFhirDateTimeBoundaries(Period period)
        {
            if (period.Start is { } start)
                Assert.IsTrue(M.FhirDateTime.IsValidValue(start), $"Start is not a valid FHIR dateTime: {start}");
            if (period.End is { } end)
                Assert.IsTrue(M.FhirDateTime.IsValidValue(end), $"End is not a valid FHIR dateTime: {end}");
        }

        private static void AssertValidFhirDateBoundaries(Period period)
        {
            if (period.Start is { } start)
                Assert.IsTrue(M.Date.IsValidValue(start), $"Start is not a valid FHIR date: {start}");
            if (period.End is { } end)
                Assert.IsTrue(M.Date.IsValidValue(end), $"End is not a valid FHIR date: {end}");
        }

        [TestMethod]
        public void ConvertCqlIntervalOfTime_Period_AnchorsTimesOnMinimumFhirDate()
        {
            var low = new CqlTime(10, 30, 0, null, 0, 0);
            var high = new CqlTime(16, 45, 15, 123, 0, 0);
            var interval = new CqlInterval<CqlTime>(low, high, lowClosed: true, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("0001-01-01T10:30:00Z", converted.Start);
            Assert.AreEqual("0001-01-01T16:45:15.123Z", converted.End);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfTime_Period_DropsVestigialOffset()
        {
            // CqlTime has no timezone concept; a vestigial offset cannot arise from CQL source.
            // A non-UTC offset passed through would render 0001-01-01T00:30:00+02:00 — an instant
            // before year 1 that FhirDateTime.IsValidValue rejects and the SDK cannot read back.
            // All boundaries therefore carry Z regardless of any offset on the CqlTime.
            var low = new CqlTime(0, 30, 0, null, 2, 0);
            var high = new CqlTime(1, 0, 0, null, -5, 30);
            var interval = new CqlInterval<CqlTime>(low, high, lowClosed: true, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("0001-01-01T00:30:00Z", converted.Start);
            Assert.AreEqual("0001-01-01T01:00:00Z", converted.End);
            Assert.IsTrue(M.FhirDateTime.IsValidValue(converted.Start!), $"Start is not valid FHIR dateTime: {converted.Start}");
            Assert.IsTrue(M.FhirDateTime.IsValidValue(converted.End!), $"End is not valid FHIR dateTime: {converted.End}");
        }

        [TestMethod]
        public void ConvertCqlIntervalOfTime_Period_PreservesPrecisionAndPadsAndAnchorsInUtc()
        {
            // A time with minute precision and no timezone offset is anchored in UTC — a FHIR dateTime
            // with a time component must carry an offset, and a Time has none to default — and its
            // seconds are zero-padded, with the original precision preserved in the time-precision
            // extension.
            var low = new CqlTime(10, 30, null, null, null, null);
            var interval = new CqlInterval<CqlTime>(low, null, lowClosed: true, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("0001-01-01T10:30:00Z", converted.Start);
            var precisionExtension = converted.StartElement.GetExtension(Hl7.Cql.Fhir.FhirTypeConverter.TimePrecisionExtensionUrl);
            Assert.AreEqual("min", (precisionExtension?.Value as Code)?.Value);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfTime_Period_AnchorsSecondPrecisionWithoutOffsetInUtc()
        {
            var low = new CqlTime(10, 30, 15, null, null, null);
            var high = new CqlTime(16, 45, 15, 123, null, null);
            var interval = new CqlInterval<CqlTime>(low, high, lowClosed: true, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("0001-01-01T10:30:15Z", converted.Start);
            Assert.AreEqual("0001-01-01T16:45:15.123Z", converted.End);
            Assert.IsNull(converted.StartElement.GetExtension(Hl7.Cql.Fhir.FhirTypeConverter.TimePrecisionExtensionUrl));
            Assert.IsNull(converted.EndElement.GetExtension(Hl7.Cql.Fhir.FhirTypeConverter.TimePrecisionExtensionUrl));
        }

        [TestMethod]
        public void ConvertCqlTime_Time_KeepsAbsentOffsetAbsent()
        {
            // FHIR time has no timezone offset concept, so the default offset applied to dateTime
            // values must not leak into it.
            Assert.AreEqual("10:00:00", FhirTypeConverter.Convert<Time>(new CqlTime(10, null, null, null, null, null))!.Value);
            Assert.AreEqual("10:30:00", FhirTypeConverter.Convert<Time>(new CqlTime(10, 30, null, null, null, null))!.Value);
            Assert.AreEqual("10:30:15", FhirTypeConverter.Convert<Time>(new CqlTime(10, 30, 15, null, null, null))!.Value);
            Assert.AreEqual("10:30:15.123", FhirTypeConverter.Convert<Time>(new CqlTime(10, 30, 15, 123, null, null))!.Value);
        }

        [TestMethod]
        public void ConvertCqlTime_Time_DropsVestigialOffset()
        {
            // A CqlTime carrying an offset cannot arise from CQL source — CQL's Time type has no
            // timezone — and FHIR time forbids a timezone offset (R4: "A time zone SHALL NOT be
            // present"), so an artificially constructed offset is unconditionally dropped.
            Assert.AreEqual("10:30:00", FhirTypeConverter.Convert<Time>(new CqlTime(10, 30, null, null, 0, 0))!.Value);
            Assert.AreEqual("10:30:00", FhirTypeConverter.Convert<Time>(new CqlTime(10, 30, null, null, 2, 0))!.Value);
            Assert.AreEqual("10:30:15", FhirTypeConverter.Convert<Time>(new CqlTime(10, 30, 15, null, 2, 0))!.Value);
        }

        [TestMethod]
        public void ConvertCqlIntervalOfTime_Period_DropsMinutesOnlyVestigialOffset()
        {
            // CqlTime's constructor does not validate that an offset minute is paired with an offset
            // hour; a minutes-only offset is still a vestigial offset that must be dropped,
            // exactly as a full hh:mm offset is.
            var interval = new CqlInterval<CqlTime>(
                new CqlTime(10, 30, null, null, null, 30),
                new CqlTime(12, 30, 15, null, null, -30),
                lowClosed: true, highClosed: true);

            var converted = FhirTypeConverter.Convert<Period>(interval);

            Assert.IsNotNull(converted);
            Assert.AreEqual("0001-01-01T10:30:00Z", converted.Start);
            Assert.AreEqual("0001-01-01T12:30:15Z", converted.End);
            Assert.IsTrue(M.FhirDateTime.IsValidValue(converted.Start!), $"Start is not valid FHIR dateTime: {converted.Start}");
            Assert.IsTrue(M.FhirDateTime.IsValidValue(converted.End!), $"End is not valid FHIR dateTime: {converted.End}");
        }

        [TestMethod]
        public void ConvertCqlCode_Code()
        {
            var code = new CqlCode { code = "123" };

            var converted = FhirTypeConverter.Convert<Code>(code);

            Assert.IsNotNull(converted);
            Assert.AreEqual("123", converted.Value);
        }

        [TestMethod]
        public void ConvertCqlCodeToFhir_BareCode_WhenOnlyCodePopulated()
        {
            var code = new CqlCode { code = "123" };

            var converted = FhirTypeConverter.ConvertCqlCodeToFhir(code);

            var fhirCode = converted as Code;
            Assert.IsNotNull(fhirCode);
            Assert.AreEqual("123", fhirCode.Value);
        }

        [TestMethod]
        public void ConvertCqlCodeToFhir_Null_WhenNothingPopulated()
        {
            var code = new CqlCode();

            var converted = FhirTypeConverter.ConvertCqlCodeToFhir(code);

            Assert.IsNull(converted);
        }

        [TestMethod]
        public void ConvertCqlCodeToFhir_Null_WhenCodeIsEmptyAndNoMetadata()
        {
            var code = new CqlCode { code = "" };

            var converted = FhirTypeConverter.ConvertCqlCodeToFhir(code);

            Assert.IsNull(converted);
        }

        [TestMethod]
        public void ConvertCqlCodeToFhir_Coding_WhenSystemPopulated()
        {
            var code = new CqlCode("123", "http://example.org", "1.0", "Example display");

            var converted = FhirTypeConverter.ConvertCqlCodeToFhir(code);

            var coding = converted as Coding;
            Assert.IsNotNull(coding);
            Assert.AreEqual("123", coding.Code);
            Assert.AreEqual("http://example.org", coding.System);
            Assert.AreEqual("1.0", coding.Version);
            Assert.AreEqual("Example display", coding.Display);
        }

        [TestMethod]
        public void ConvertCqlCodeToFhir_Coding_WhenOnlyVersionPopulated()
        {
            var code = new CqlCode { code = "123", version = "1.0" };

            var converted = FhirTypeConverter.ConvertCqlCodeToFhir(code);

            var coding = converted as Coding;
            Assert.IsNotNull(coding);
            Assert.AreEqual("123", coding.Code);
            Assert.IsNull(coding.System);
            Assert.AreEqual("1.0", coding.Version);
            Assert.IsNull(coding.Display);
        }

        [TestMethod]
        public void ConvertCqlCodeToFhir_Coding_WhenOnlyDisplayPopulated()
        {
            var code = new CqlCode { code = "123", display = "Example display" };

            var converted = FhirTypeConverter.ConvertCqlCodeToFhir(code);

            var coding = converted as Coding;
            Assert.IsNotNull(coding);
            Assert.AreEqual("123", coding.Code);
            Assert.IsNull(coding.System);
            Assert.IsNull(coding.Version);
            Assert.AreEqual("Example display", coding.Display);
        }

        [TestMethod]
        public void ConvertCode_CqlCode()
        {
            var converted = FhirTypeConverter.Convert<CqlCode>(new Code("123"));

            Assert.IsNotNull(converted);
            Assert.AreEqual("123", converted.code);
            Assert.IsNull(converted.system);
        }

        [TestMethod]
        public void ConvertCoding_CqlCode()
        {
            var coding = new Coding("http://example.org", "123", "Example display") { Version = "1.0" };

            var converted = FhirTypeConverter.Convert<CqlCode>(coding);

            Assert.IsNotNull(converted);
            Assert.AreEqual("123", converted.code);
            Assert.AreEqual("http://example.org", converted.system);
            Assert.AreEqual("1.0", converted.version);
            Assert.AreEqual("Example display", converted.display);
        }

        [TestMethod]
        public void ConvertLong_FhirString()
        {
            var converted = FhirTypeConverter.Convert<FhirString>(42L);

            Assert.IsNotNull(converted);
            Assert.AreEqual("42", converted.Value);
        }

        [TestMethod]
        public void ConvertPeriodToCqlInterval_DateHint_ReturnsIntervalOfCqlDate()
        {
            var period = new Period(new FhirDateTime(2024, 1, 1), new FhirDateTime(2024, 12, 31));

            var converted = FhirTypeConverter.ConvertPeriodToCqlInterval(period, "Date");

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<CqlDate>));
        }

        [TestMethod]
        public void ConvertPeriodToCqlInterval_NoHint_ReturnsIntervalOfCqlDateTime()
        {
            var period = new Period(new FhirDateTime(2024, 1, 1), new FhirDateTime(2024, 12, 31));

            var converted = FhirTypeConverter.ConvertPeriodToCqlInterval(period, null);

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<CqlDateTime>));
        }

        [TestMethod]
        public void ConvertPeriodToCqlInterval_WrappedDateHint_ReturnsIntervalOfCqlDate()
        {
            var period = new Period(new FhirDateTime(2024, 1, 1), new FhirDateTime(2024, 12, 31));

            var converted = FhirTypeConverter.ConvertPeriodToCqlInterval(period, "Interval<Date>");

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<CqlDate>));
        }

        [TestMethod]
        public void Convert_Range_CqlLongInterval()
        {
            // 5000000000 does not fit an Integer, which is what makes the Long reading of a Range necessary.
            var range = new Hl7.Fhir.Model.Range
            {
                Low = new Quantity { Value = 1, Unit = "1" },
                High = new Quantity { Value = 5000000000m, Unit = "1" }
            };

            var converted = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(converted);
            Assert.AreEqual(1L, converted.low);
            Assert.AreEqual(5000000000L, converted.high);
        }

        [TestMethod]
        public void Convert_Range_CqlLongInterval_BoundsAreClosed()
        {
            var range = new Hl7.Fhir.Model.Range
            {
                Low = new Quantity { Value = 1, Unit = "1" },
                High = new Quantity { Value = 10, Unit = "1" }
            };

            var converted = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(converted);
            Assert.IsTrue(converted.lowClosed);
            Assert.IsTrue(converted.highClosed);
        }

        [TestMethod]
        public void Convert_Range_CqlLongInterval_OmitsBoundForAbsentLowBound()
        {
            var range = new Hl7.Fhir.Model.Range { High = new Quantity { Value = 10, Unit = "1" } };

            var converted = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(converted);
            Assert.IsNull(converted.low);
            Assert.AreEqual(10L, converted.high);
        }

        [TestMethod]
        public void Convert_Range_CqlLongInterval_OmitsBoundForAbsentHighBound()
        {
            var range = new Hl7.Fhir.Model.Range { Low = new Quantity { Value = 1, Unit = "1" } };

            var converted = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(converted);
            Assert.AreEqual(1L, converted.low);
            Assert.IsNull(converted.high);
        }

        [TestMethod]
        public void Convert_Range_CqlLongInterval_OmitsBoundForBoundWithoutValue()
        {
            var range = new Hl7.Fhir.Model.Range { Low = new Quantity { Unit = "1" }, High = new Quantity { Unit = "1" } };

            var converted = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(converted);
            Assert.IsNull(converted.low);
            Assert.IsNull(converted.high);
        }

        [TestMethod]
        public void Convert_Range_CqlLongInterval_TruncatesFractionalBoundsTowardsZero()
        {
            // Same semantics as the Integer reading of a Range: the C# decimal->integral conversion
            // rounds towards zero.
            var range = new Hl7.Fhir.Model.Range
            {
                Low = new Quantity { Value = -2.7m, Unit = "1" },
                High = new Quantity { Value = 10.9m, Unit = "1" }
            };

            var convertedLong = FhirTypeConverter.Convert<CqlInterval<long?>>(range);
            var convertedInt = FhirTypeConverter.Convert<CqlInterval<int?>>(range);

            Assert.IsNotNull(convertedLong);
            Assert.AreEqual(-2L, convertedLong.low);
            Assert.AreEqual(10L, convertedLong.high);

            Assert.IsNotNull(convertedInt);
            Assert.AreEqual(-2, convertedInt.low);
            Assert.AreEqual(10, convertedInt.high);
        }

        [TestMethod]
        public void Convert_Range_CqlLongInterval_ThrowsForBoundOutsideLongRange()
        {
            // Also the behaviour of the Integer reading for a value outside its range.
            var range = new Hl7.Fhir.Model.Range { Low = new Quantity { Value = 20000000000000000000m, Unit = "1" } };

            Assert.ThrowsExactly<OverflowException>(() => FhirTypeConverter.Convert<CqlInterval<long?>>(range));
        }

        [TestMethod]
        public void Convert_Range_CqlLongInterval_ThrowsForBoundBelowLongRange()
        {
            var range = new Hl7.Fhir.Model.Range { Low = new Quantity { Value = -20000000000000000000m, Unit = "1" } };

            Assert.ThrowsExactly<OverflowException>(() => FhirTypeConverter.Convert<CqlInterval<long?>>(range));
        }

        [TestMethod]
        public void RoundTrip_CqlLongInterval_Range_PreservesBounds()
        {
            var interval = new CqlInterval<long?>(1L, 5000000000L, lowClosed: true, highClosed: true);

            var range = FhirTypeConverter.Convert<Hl7.Fhir.Model.Range>(interval);
            var roundTripped = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(roundTripped);
            Assert.AreEqual(interval.low, roundTripped.low);
            Assert.AreEqual(interval.high, roundTripped.high);
            Assert.IsTrue(roundTripped.lowClosed);
            Assert.IsTrue(roundTripped.highClosed);
        }

        [TestMethod]
        public void RoundTrip_CqlLongInterval_Range_ReadsBoundsCarryingTheQuantityPrecisionExtension()
        {
            var interval = new CqlInterval<long?>(1L, 10L, lowClosed: true, highClosed: true);

            var range = FhirTypeConverter.Convert<Hl7.Fhir.Model.Range>(interval);

            Assert.IsNotNull(range);
            Assert.IsNotNull(range.Low.GetExtension(Hl7.Cql.Fhir.FhirTypeConverter.QuantityPrecisionExtensionUrl));
            Assert.IsNotNull(range.High.GetExtension(Hl7.Cql.Fhir.FhirTypeConverter.QuantityPrecisionExtensionUrl));

            var roundTripped = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(roundTripped);
            Assert.AreEqual(1L, roundTripped.low);
            Assert.AreEqual(10L, roundTripped.high);
        }

        [TestMethod]
        public void RoundTrip_CqlLongInterval_Range_ExpressesOpenBoundsAsTheirClosedEquivalent()
        {
            var interval = new CqlInterval<long?>(1L, 10L, lowClosed: false, highClosed: false);

            var range = FhirTypeConverter.Convert<Hl7.Fhir.Model.Range>(interval);
            var roundTripped = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(roundTripped);
            Assert.AreEqual(2L, roundTripped.low);
            Assert.AreEqual(9L, roundTripped.high);
            Assert.IsTrue(roundTripped.lowClosed);
            Assert.IsTrue(roundTripped.highClosed);
        }

        [TestMethod]
        public void RoundTrip_CqlLongInterval_Range_OmitsAbsentBound()
        {
            var interval = new CqlInterval<long?>(null, 5000000000L, lowClosed: false, highClosed: true);

            var range = FhirTypeConverter.Convert<Hl7.Fhir.Model.Range>(interval);
            var roundTripped = FhirTypeConverter.Convert<CqlInterval<long?>>(range);

            Assert.IsNotNull(roundTripped);
            Assert.IsNull(range!.Low);
            Assert.IsNull(roundTripped.low);
            Assert.AreEqual(false, roundTripped.lowClosed);
            Assert.AreEqual(5000000000L, roundTripped.high);
        }

        [TestMethod]
        public void ConvertRangeToCqlInterval_IntegerHint_ReturnsIntervalOfInteger()
        {
            var converted = FhirTypeConverter.ConvertRangeToCqlInterval(UnitlessRange(), "Integer");

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<int?>));
        }

        [TestMethod]
        public void ConvertRangeToCqlInterval_DecimalHint_ReturnsIntervalOfDecimal()
        {
            var converted = FhirTypeConverter.ConvertRangeToCqlInterval(UnitlessRange(), "Decimal");

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<decimal?>));
        }

        [TestMethod]
        public void ConvertRangeToCqlInterval_LongHint_ReturnsIntervalOfLong()
        {
            var converted = FhirTypeConverter.ConvertRangeToCqlInterval(UnitlessRange(), "Long");

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<long?>));
        }

        [TestMethod]
        public void ConvertRangeToCqlInterval_WrappedLongHint_ReturnsIntervalOfLong()
        {
            var converted = FhirTypeConverter.ConvertRangeToCqlInterval(UnitlessRange(), "Interval<Long>");

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<long?>));
        }

        [TestMethod]
        public void ConvertRangeToCqlInterval_NoHint_ReturnsIntervalOfCqlQuantity()
        {
            var converted = FhirTypeConverter.ConvertRangeToCqlInterval(UnitlessRange(), null);

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<CqlQuantity>));
        }

        [TestMethod]
        public void ConvertRangeToCqlInterval_EmptyHint_ReturnsIntervalOfCqlQuantity()
        {
            var converted = FhirTypeConverter.ConvertRangeToCqlInterval(UnitlessRange(), "");

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<CqlQuantity>));
        }

        [TestMethod]
        public void ConvertRangeToCqlInterval_UnrecognizedHint_ReturnsIntervalOfCqlQuantity()
        {
            var converted = FhirTypeConverter.ConvertRangeToCqlInterval(UnitlessRange(), "Quantity");

            Assert.IsInstanceOfType(converted, typeof(CqlInterval<CqlQuantity>));
        }

        [TestMethod]
        public void ConvertRangeToCqlInterval_NullRange_ReturnsNull()
        {
            Assert.IsNull(FhirTypeConverter.ConvertRangeToCqlInterval(null, "Long"));
            Assert.IsNull(FhirTypeConverter.ConvertRangeToCqlInterval(null, null));
        }

        // The converter FhirCqlContext builds is not exposed on the context, but the operators it wires
        // it into are: ICqlOperators.Convert<T> delegates straight to that converter, so these tests
        // exercise the full CreateOperators wiring.
        private static string? ConvertOffsetLessDateTimeThroughContext(
            DateTimeOffset? now,
            FhirCqlContextOptions? options = null) =>
            FhirCqlContext.WithDataSource(now: now, options: options)
                .Operators
                .Convert<FhirDateTime>(new CqlDateTime(2014, 2, 1, 10, 30, null, null, null, null))
                ?.Value;

        [TestMethod]
        public void CreateOperators_EvaluationRequestOffset_IsTheDefaultForOffsetLessValues()
        {
            var now = new DateTimeOffset(2024, 6, 1, 9, 0, 0, TimeSpan.FromHours(2));

            Assert.AreEqual("2014-02-01T10:30:00+02:00", ConvertOffsetLessDateTimeThroughContext(now));
        }

        [TestMethod]
        public void CreateOperators_NoEvaluationRequestTimestamp_DefaultsToUtc()
        {
            // CqlOperators synthesizes a UTC evaluation timestamp when 'now' is omitted, so UTC is the
            // matching converter default rather than a deviation from the specification.
            Assert.AreEqual("2014-02-01T10:30:00Z", ConvertOffsetLessDateTimeThroughContext(now: null));
        }

        [TestMethod]
        public void CreateOperators_OverrideConverterTimezoneOffset_WinsOverTheEvaluationRequestOffset()
        {
            var now = new DateTimeOffset(2024, 6, 1, 9, 0, 0, TimeSpan.FromHours(2));
            var options = new FhirCqlContextOptions { OverrideConverterTimezoneOffset = TimeSpan.FromHours(-5) };

            Assert.AreEqual("2014-02-01T10:30:00-05:00", ConvertOffsetLessDateTimeThroughContext(now, options));
        }

        [TestMethod]
        public void CreateOperators_OverrideTypeConverter_IgnoresTheEvaluationRequestOffset()
        {
            // A wholesale converter override is used as-is, offsets and all.
            var now = new DateTimeOffset(2024, 6, 1, 9, 0, 0, TimeSpan.FromHours(2));
            var options = new FhirCqlContextOptions { OverrideTypeConverter = FhirTypeConverter };

            Assert.AreEqual("2014-02-01T10:30:00Z", ConvertOffsetLessDateTimeThroughContext(now, options));
        }

        [TestMethod]
        public void CreateOperators_ZeroOverrideConverterTimezoneOffset_EmitsUtc()
        {
            // An explicitly requested UTC is a request, not an absent override, so it beats the
            // evaluation request timestamp's own offset.
            var now = new DateTimeOffset(2024, 6, 1, 9, 0, 0, TimeSpan.FromHours(2));
            var options = new FhirCqlContextOptions { OverrideConverterTimezoneOffset = TimeSpan.Zero };

            Assert.AreEqual("2014-02-01T10:30:00Z", ConvertOffsetLessDateTimeThroughContext(now, options));
        }

        [TestMethod]
        [DataRow(0, "Z", DisplayName = "UTC evaluation request")]
        [DataRow(2, "+02:00", DisplayName = "+02:00 evaluation request")]
        public void CreateOperators_OffsetLessMeasurementPeriod_EmitsEveryBoundaryAtTheEvaluationRequestOffset(
            int requestOffsetHours, string expectedOffset)
        {
            // Interval[@2024-01-01T00:00:00.000, @2025-01-01T00:00:00.000) and @2024-01-01T00, built the
            // way generated C# builds them, so each value is offset-less.
            var now = new DateTimeOffset(2024, 6, 1, 9, 0, 0, TimeSpan.FromHours(requestOffsetHours));
            var operators = FhirCqlContext.WithDataSource(now: now).Operators;
            var low = operators.DateTime(2024, 1, 1, 0, 0, 0, 0, offset: null);
            var high = operators.DateTime(2025, 1, 1, 0, 0, 0, 0, offset: null);
            var hour = operators.DateTime(2024, 1, 1, 0, null, null, null, offset: null);

            var period = operators.Convert<Period>(operators.Interval(low, high, true, false))!;
            var lowValue = operators.Convert<FhirDateTime>(low)!.Value;
            var hourValue = operators.Convert<FhirDateTime>(hour)!.Value;

            foreach (var v in new[] { period.Start, period.End, lowValue, hourValue })
                Assert.IsTrue(M.FhirDateTime.IsValidValue(v!), $"Not a valid FHIR dateTime: {v}");
            Assert.AreEqual("2024-01-01T00:00:00.000" + expectedOffset, period.Start);
            Assert.AreEqual("2024-12-31T23:59:59.999" + expectedOffset, period.End);
            Assert.AreEqual(period.Start, lowValue);
            Assert.AreEqual("2024-01-01T00:00:00" + expectedOffset, hourValue);

            // Half an hour after the measurement period ends, in the evaluation request's timezone, is
            // outside the period, so it has to be after the emitted Period's end as well.
            var justAfterTheEnd = new DateTimeOffset(2025, 1, 1, 0, 30, 0, now.Offset);
            var emittedEnd = DateTimeOffset.Parse(period.End!, System.Globalization.CultureInfo.InvariantCulture);
            Assert.IsTrue(emittedEnd < justAfterTheEnd, $"The emitted Period ends at {period.End}, after {justAfterTheEnd:O}");
        }

        private static Hl7.Cql.Operators.ICqlOperators OperatorsAtPlusTwo() =>
            FhirCqlContext.WithDataSource(now: new DateTimeOffset(2024, 6, 1, 9, 0, 0, TimeSpan.FromHours(2))).Operators;

        [TestMethod]
        public void DateTime_WithoutOffset_CarriesTheEvaluationRequestOffset()
        {
            var operators = OperatorsAtPlusTwo();
            var value = operators.DateTime(2014, 2, 1, 10, 30, 0, null, offset: null)!;

            Assert.AreEqual(2m, operators.TimezoneOffsetFrom(value));
            Assert.AreEqual(2m, operators.TimezoneOffsetFrom(operators.DateTime(2014, 2, 1, null, null, null, null, offset: null)));
            Assert.AreEqual(-5m, operators.TimezoneOffsetFrom(operators.DateTime(2014, 2, 1, 10, null, null, null, offset: -5m)));

            var emitted = operators.Convert<FhirDateTime>(value)!.Value;
            Assert.AreEqual("2014-02-01T10:30:00+02:00", emitted);
            Assert.IsTrue(M.FhirDateTime.IsValidValue(emitted!));
        }

        [TestMethod]
        public void DateTime_WithoutOffset_NearMeasurementPeriodStart_ComparesAtTheEvaluationRequestOffset()
        {
            // 01:00 at +02:00 is 23:00Z on the previous day, so the value lies before a measurement period
            // that starts at 2025-01-01T00:00Z; taken as UTC it would fall inside it.
            var operators = OperatorsAtPlusTwo();
            var value = operators.DateTime(2025, 1, 1, 1, 0, 0, 0, offset: null);
            var periodStart = operators.DateTime(2025, 1, 1, 0, 0, 0, 0, offset: 0m);
            var periodEnd = operators.DateTime(2026, 1, 1, 0, 0, 0, 0, offset: 0m);
            var period = operators.Interval(periodStart, periodEnd, true, false);

            Assert.IsFalse(operators.In(value, period, null));
            Assert.IsFalse(operators.SameOrAfter(value, periodStart, "hour"));
            Assert.AreEqual(1, operators.DurationBetween(value, periodStart, "hour"));
            Assert.AreEqual("2025-01-01T01:00:00.000+02:00", operators.Convert<FhirDateTime>(value)!.Value);
        }

        [TestMethod]
        public void TimeComponent_NormalizesToTheEvaluationRequestOffset()
        {
            var operators = OperatorsAtPlusTwo();
            var utc = operators.DateTime(2014, 2, 1, 10, 30, 0, 0, offset: 0m);
            var local = operators.DateTime(2014, 2, 1, 10, 30, 0, 0, offset: null);

            Assert.AreEqual(12, operators.TimeComponent(utc)!.Value.Hour);
            Assert.AreEqual(30, operators.TimeComponent(utc)!.Value.Minute);
            Assert.AreEqual(10, operators.TimeComponent(local)!.Value.Hour);
        }

        [TestMethod]
        public void NegativeFractionalRequestOffset_IsDefaultedConvertedAndUsedForTimeFrom()
        {
            var operators = FhirCqlContext.WithDataSource(now: new DateTimeOffset(2024, 6, 1, 9, 0, 0, new TimeSpan(-5, -30, 0))).Operators;
            var low = operators.DateTime(2024, 1, 1, 0, 0, 0, 0, offset: null);
            var high = operators.DateTime(2025, 1, 1, 0, 0, 0, 0, offset: null);

            Assert.AreEqual(-5.5m, operators.TimezoneOffsetFrom(low));
            var period = operators.Convert<Period>(operators.Interval(low, high, true, false))!;
            Assert.IsTrue(M.FhirDateTime.IsValidValue(period.Start!));
            Assert.IsTrue(M.FhirDateTime.IsValidValue(period.End!));
            Assert.AreEqual("2024-01-01T00:00:00.000-05:30", period.Start);
            Assert.AreEqual("2024-12-31T23:59:59.999-05:30", period.End);

            // 10:30Z is 05:00 at -05:30.
            var time = operators.TimeComponent(operators.DateTime(2014, 2, 1, 10, 30, 0, 0, offset: 0m))!.Value;
            Assert.AreEqual(5, time.Hour);
            Assert.AreEqual(0, time.Minute);
        }

        [TestMethod]
        public void ToDateTimeFromString_WithoutOffset_CarriesTheEvaluationRequestOffset()
        {
            var operators = FhirCqlContext.WithDataSource(now: new DateTimeOffset(2024, 6, 1, 9, 0, 0, new TimeSpan(-5, -30, 0))).Operators;
            var value = operators.ConvertStringToDateTime("2014-02-01T10:30:00")!;

            Assert.AreEqual(-5.5m, value.Value.RationalOffset);
            var emitted = operators.Convert<FhirDateTime>(value)!.Value;
            Assert.AreEqual("2014-02-01T10:30:00-05:30", emitted);
            Assert.IsTrue(M.FhirDateTime.IsValidValue(emitted!));
            Assert.AreEqual(-2m, operators.TimezoneOffsetFrom(operators.ConvertStringToDateTime("2014-02-01T10:30:00-02:00")));
            Assert.IsNull(operators.ConvertStringToDateTime("2014-02-01")!.Value.OffsetHour);
            // 10:30 at -05:30 is 16:00Z.
            Assert.IsTrue(operators.Before(value, operators.DateTime(2014, 2, 1, 16, 1, 0, 0, offset: 0m), "minute"));
        }

        [TestMethod]
        public void OverrideConverterTimezoneOffset_SubMinuteOrOutOfRange_ThrowsAtOptionsConstruction()
        {
            var tooWide = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => new FhirCqlContextOptions { OverrideConverterTimezoneOffset = TimeSpan.FromHours(15) });
            var subMinute = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => new FhirCqlContextOptions { OverrideConverterTimezoneOffset = TimeSpan.FromSeconds(90) });

            Assert.AreEqual(nameof(FhirCqlContextOptions.OverrideConverterTimezoneOffset), tooWide.ParamName);
            Assert.AreEqual(nameof(FhirCqlContextOptions.OverrideConverterTimezoneOffset), subMinute.ParamName);
        }

        private static Hl7.Fhir.Model.Range UnitlessRange() =>
            new()
            {
                Low = new Quantity { Value = 1, Unit = "1" },
                High = new Quantity { Value = 10, Unit = "1" }
            };
    }
}
