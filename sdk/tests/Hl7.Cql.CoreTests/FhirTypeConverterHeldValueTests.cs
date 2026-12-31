/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;
using Hl7.Cql.Iso8601;
using Hl7.Cql.Primitives;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using FhirSystemDate = Hl7.Fhir.ElementModel.Types.Date;
using FhirSystemDateTime = Hl7.Fhir.ElementModel.Types.DateTime;
using FhirSystemTime = Hl7.Fhir.ElementModel.Types.Time;

namespace CoreTests
{
    using TypeConverter = Hl7.Cql.Conversion.TypeConverter;

    /// <summary>
    /// A converter that was asked to leaves the CQL value converted from a FHIR date, dateTime, instant or time
    /// element on that element. These tests show that a conversion of an element that holds a value gives the
    /// result a conversion of a new element gives, and that a converter that was not asked to holds nothing.
    /// </summary>
    [TestClass]
    [TestCategory("UnitTest")]
    public class FhirTypeConverterHeldValueTests
    {
        private const string TimePrecisionExtensionUrl = FhirTypeConverter.TimePrecisionExtensionUrl;

        private static readonly TypeConverter Converter =
            FhirTypeConverter.Create(ModelInfo.ModelInspector, defaultTimezoneOffset: null, holdConvertedDateTimeValues: true);

        private static readonly TypeConverter ConverterWithDefaultOffset =
            FhirTypeConverter.Create(ModelInfo.ModelInspector, TimeSpan.FromHours(-5), holdConvertedDateTimeValues: true);

        private static readonly TypeConverter ConverterThatHoldsNothing = FhirTypeConverter.Create(ModelInfo.ModelInspector);

        private static readonly Type HeldDateTimeOfDateTime =
            typeof(FhirTypeConverter.HeldValue<FhirTypeConverter.ParsedValue<FhirSystemDateTime>, CqlDateTime>);

        private static readonly Type HeldDateOfDate =
            typeof(FhirTypeConverter.HeldValue<FhirTypeConverter.ParsedValue<FhirSystemDate>, CqlDate>);

        private static readonly Type HeldDateTimeOfDate =
            typeof(FhirTypeConverter.HeldValue<FhirTypeConverter.ParsedValue<FhirSystemDate>, CqlDateTime>);

        private static readonly Type HeldTimeOfTime =
            typeof(FhirTypeConverter.HeldValue<FhirTypeConverter.ParsedValue<FhirSystemTime>, CqlTime>);

        private static readonly Type HeldDateTimeOfInstant =
            typeof(FhirTypeConverter.HeldValue<FhirTypeConverter.ExactInstant, CqlDateTime>);

        private static int HeldCount(Base element, Type heldType) => element.Annotations(heldType).Count();

        private static FhirDateTime NewDateTime(string? text, string? declaredPrecision = null)
        {
            var element = new FhirDateTime(text);
            if (declaredPrecision is not null)
                element.AddExtension(TimePrecisionExtensionUrl, new Code(declaredPrecision));
            return element;
        }

        private static Time NewTime(string? text, string? declaredPrecision = null)
        {
            var element = new Time(text);
            if (declaredPrecision is not null)
                element.AddExtension(TimePrecisionExtensionUrl, new Code(declaredPrecision));
            return element;
        }

        // The text a value renders as does not show every component, so the precision and offset are listed too.
        private static string? Describe(CqlDateTime? value) =>
            value is null
                ? null
                : $"{value} {value.Value.Precision} offset {Describe(value.Value.OffsetHour)}:{Describe(value.Value.OffsetMinute)}";

        private static string? Describe(CqlDate? value) => value is null ? null : $"{value} {value.Value.Precision}";

        private static string? Describe(CqlTime? value) => value is null ? null : $"{value} {value.Value.Precision}";

        private static string Describe(int? component) => component?.ToString(CultureInfo.InvariantCulture) ?? "-";

        #region A converter holds values only when asked to

        [TestMethod]
        public void Create_HoldConvertedDateTimeValuesOmitted_ConverterHoldsNothing()
        {
            Assert.AreSame(FhirTypeConverter.Default, ConverterThatHoldsNothing);
            Assert.AreSame(FhirTypeConverter.Default, FhirTypeConverter.Create(ModelInfo.ModelInspector, null));
            Assert.AreSame(FhirTypeConverter.Default, FhirTypeConverter.Create(ModelInfo.ModelInspector, null, holdConvertedDateTimeValues: false));

            var dateTime = new FhirDateTime("2024-02-29T10:30:15Z");
            var date = new Date("2024-02-29");
            var time = new Time("10:30:15");
            var instant = new Instant(new DateTimeOffset(2024, 2, 29, 10, 30, 15, TimeSpan.Zero));

            foreach (var converter in new[] { FhirTypeConverter.Default, FhirTypeConverter.Create(ModelInfo.ModelInspector, TimeSpan.FromHours(2)) })
            {
                var first = converter.Convert<CqlDateTime>(dateTime);
                var second = converter.Convert<CqlDateTime>(dateTime);
                Assert.AreEqual(first, second);
                Assert.AreNotSame(first, second);
                Assert.AreNotSame(converter.Convert<CqlDate>(dateTime), converter.Convert<CqlDate>(dateTime));
                Assert.AreNotSame(converter.Convert<CqlDate>(date), converter.Convert<CqlDate>(date));
                Assert.AreNotSame(converter.Convert<CqlDateTime>(date), converter.Convert<CqlDateTime>(date));
                Assert.AreNotSame(converter.Convert<CqlTime>(time), converter.Convert<CqlTime>(time));
                Assert.AreNotSame(converter.Convert<CqlDateTime>(instant), converter.Convert<CqlDateTime>(instant));
            }

            Assert.AreEqual(0, HeldCount(dateTime, HeldDateTimeOfDateTime));
            Assert.AreEqual(0, HeldCount(date, HeldDateOfDate));
            Assert.AreEqual(0, HeldCount(date, HeldDateTimeOfDate));
            Assert.AreEqual(0, HeldCount(time, HeldTimeOfTime));
            Assert.AreEqual(0, HeldCount(instant, HeldDateTimeOfInstant));
            Assert.AreEqual(0, dateTime.Annotations(typeof(object)).Count());
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Create_SameArguments_ReturnsTheSameConverterAndNeverOneOfTheOtherKind(bool customModel)
        {
            var model = customModel ? new Hl7.Fhir.Introspection.ModelInspector(Hl7.Fhir.Specification.FhirRelease.R4) : ModelInfo.ModelInspector;
            foreach (var offset in new TimeSpan?[] { null, TimeSpan.Zero, TimeSpan.FromHours(2) })
            {
                var holding = FhirTypeConverter.Create(model, offset, holdConvertedDateTimeValues: true);
                var plain = FhirTypeConverter.Create(model, offset, holdConvertedDateTimeValues: false);

                Assert.AreNotSame(holding, plain);
                Assert.AreSame(holding, FhirTypeConverter.Create(model, offset, holdConvertedDateTimeValues: true));
                Assert.AreSame(plain, FhirTypeConverter.Create(model, offset, holdConvertedDateTimeValues: false));
                Assert.AreSame(plain, FhirTypeConverter.Create(model, offset));

                var element = new FhirDateTime("2024-02-29T10:30:15Z");
                Assert.AreNotSame(plain.Convert<CqlDateTime>(element), plain.Convert<CqlDateTime>(element));
                Assert.AreEqual(0, HeldCount(element, HeldDateTimeOfDateTime));
                Assert.AreSame(holding.Convert<CqlDateTime>(element), holding.Convert<CqlDateTime>(element));
                Assert.AreEqual(1, HeldCount(element, HeldDateTimeOfDateTime));
            }
        }

        [TestMethod]
        public void Convert_ConverterThatHoldsNothingOnElementThatHoldsAValue_ConvertsAndLeavesTheHeldValue()
        {
            var element = new FhirDateTime("2024-02-29T10:30:15Z");
            var held = Converter.Convert<CqlDateTime>(element);

            var plain = ConverterThatHoldsNothing.Convert<CqlDateTime>(element);

            Assert.AreEqual(held, plain);
            Assert.AreNotSame(held, plain);
            Assert.AreSame(held, Converter.Convert<CqlDateTime>(element));

            element.Value = "2025-01-01T00:00:00Z";
            Assert.AreEqual("2025-01-01T00:00:00Z Second offset 0:0", Describe(ConverterThatHoldsNothing.Convert<CqlDateTime>(element)));
            Assert.AreEqual("2025-01-01T00:00:00Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));
        }

        [TestMethod]
        public void FhirCqlContext_HoldConvertedDateTimeValues_DecidesWhetherElementsHoldValues()
        {
            Assert.IsFalse(FhirCqlContextOptions.Default.HoldConvertedDateTimeValues);
            Assert.IsFalse(new FhirCqlContextOptions().HoldConvertedDateTimeValues);

            var element = new FhirDateTime("2024-02-29T10:30:15Z");
            var now = new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.FromHours(2));

            foreach (var context in new[] { FhirCqlContext.ForBundle(), FhirCqlContext.ForBundle(now: now), FhirCqlContext.WithDataSource() })
            {
                var operators = context.Operators;
                Assert.AreNotSame(operators.Convert<CqlDateTime>(element), operators.Convert<CqlDateTime>(element));
            }

            Assert.AreEqual(0, HeldCount(element, HeldDateTimeOfDateTime));

            var options = new FhirCqlContextOptions { HoldConvertedDateTimeValues = true };
            var holding = FhirCqlContext.ForBundle(options: options).Operators;
            var holdingWithNow = FhirCqlContext.WithDataSource(now: now, options: options).Operators;
            var first = holding.Convert<CqlDateTime>(element);

            Assert.AreSame(first, holding.Convert<CqlDateTime>(element));
            Assert.AreSame(first, holdingWithNow.Convert<CqlDateTime>(element));
            Assert.AreEqual(1, HeldCount(element, HeldDateTimeOfDateTime));
        }

        [TestMethod]
        public void FhirCqlContext_OverrideTypeConverter_ConverterDecidesWhetherElementsHoldValues()
        {
            var element = new FhirDateTime("2024-02-29T10:30:15Z");

            // The option does not change a converter the host supplies.
            var plain = FhirCqlContext.ForBundle(options: new FhirCqlContextOptions
            {
                OverrideTypeConverter = ConverterThatHoldsNothing,
                HoldConvertedDateTimeValues = true
            }).Operators;
            Assert.AreNotSame(plain.Convert<CqlDateTime>(element), plain.Convert<CqlDateTime>(element));
            Assert.AreEqual(0, HeldCount(element, HeldDateTimeOfDateTime));

            var holding = FhirCqlContext.ForBundle(options: new FhirCqlContextOptions { OverrideTypeConverter = Converter }).Operators;
            Assert.AreSame(holding.Convert<CqlDateTime>(element), holding.Convert<CqlDateTime>(element));
            Assert.AreEqual(1, HeldCount(element, HeldDateTimeOfDateTime));
        }

        #endregion

        #region The same result as a new element gives

        [TestMethod]
        [DataRow("2024", null, "2024 Year offset -:-")]
        [DataRow("2024-02", null, "2024-02 Month offset -:-")]
        [DataRow("2024-02-29", null, "2024-02-29 Day offset -:-")]
        [DataRow("2024-02-29T10:30:15Z", null, "2024-02-29T10:30:15Z Second offset 0:0")]
        [DataRow("2024-02-29T10:30:15+00:00", null, "2024-02-29T10:30:15Z Second offset 0:0")]
        [DataRow("2024-02-29T10:30:15.123+02:00", null, "2024-02-29T10:30:15.123+02:00 Millisecond offset 2:0")]
        [DataRow("2024-02-29T10:30:15.1-05:00", null, "2024-02-29T10:30:15.100-05:00 Millisecond offset -5:0")]
        [DataRow("2024-02-29T10:30:15+05:30", null, "2024-02-29T10:30:15+05:30 Second offset 5:30")]
        [DataRow("2024-02-29T10:30:15-09:30", null, "2024-02-29T10:30:15-09:30 Second offset -9:-30")]
        [DataRow("2024-02-29T10:30:15+14:00", null, "2024-02-29T10:30:15+14:00 Second offset 14:0")]
        [DataRow("0001-01-01T00:00:00Z", null, "0001-01-01T00:00:00Z Second offset 0:0")]
        [DataRow("9999-12-31T23:59:59.999Z", null, "9999-12-31T23:59:59.999Z Millisecond offset 0:0")]
        [DataRow("2024-02-29T10:00:00Z", "h", "2024-02-29T10Z Hour offset 0:0")]
        [DataRow("2024-02-29T10:30:00+02:00", "min", "2024-02-29T10:30+02:00 Minute offset 2:0")]
        [DataRow("2024-02-29T10:30:15+02:00", "s", "2024-02-29T10:30:15+02:00 Second offset 2:0")]
        [DataRow("2024-02-29T10:30:15.123+02:00", "ms", "2024-02-29T10:30:15.123+02:00 Millisecond offset 2:0")]
        [DataRow("2024-02-29T10:30:15Z", "d", "2024-02-29T10:30:15Z Second offset 0:0")]
        [DataRow(null, null, null)]
        [DataRow("", null, null)]
        [DataRow("abc", null, null)]
        [DataRow("2023-02-29", null, null)]
        [DataRow("2024-02-29T10", null, null)]
        [DataRow("2024-02-29T10:30:15+14:01", null, null)]
        [DataRow("2024-02-29T24:00:00Z", null, null)]
        public void ConvertFhirDateTimeToCqlDateTime_ElementConvertedBefore_GivesResultOfNewElement(
            string? text, string? declaredPrecision, string? expected)
        {
            var element = NewDateTime(text, declaredPrecision);

            var first = Converter.Convert<CqlDateTime>(element);
            var second = Converter.Convert<CqlDateTime>(element);
            var ofNewElement = Converter.Convert<CqlDateTime>(NewDateTime(text, declaredPrecision));

            Assert.AreEqual(expected, Describe(first));
            Assert.AreEqual(expected, Describe(second));
            Assert.AreEqual(expected, Describe(ofNewElement));
            Assert.AreEqual(ofNewElement, second);
        }

        [TestMethod]
        [DataRow("2024", "2024 Year")]
        [DataRow("2024-02", "2024-02 Month")]
        [DataRow("2024-02-29", "2024-02-29 Day")]
        [DataRow("2024-02-29T10:30:15.123+02:00", "2024-02-29 Day")]
        [DataRow("2024-12-31T23:30:00-05:00", "2024-12-31 Day")]
        [DataRow(null, null)]
        [DataRow("abc", null)]
        public void ConvertFhirDateTimeToCqlDate_ElementConvertedBefore_GivesResultOfNewElement(string? text, string? expected)
        {
            var element = NewDateTime(text);

            var first = Converter.Convert<CqlDate>(element);
            var second = Converter.Convert<CqlDate>(element);

            Assert.AreEqual(expected, Describe(first));
            Assert.AreEqual(expected, Describe(second));
            Assert.AreEqual(Converter.Convert<CqlDate>(NewDateTime(text)), second);
        }

        [TestMethod]
        [DataRow("2024", "2024 Year")]
        [DataRow("2024-02", "2024-02 Month")]
        [DataRow("2024-02-29", "2024-02-29 Day")]
        [DataRow("0001-01-01", "0001-01-01 Day")]
        [DataRow("9999-12-31", "9999-12-31 Day")]
        [DataRow(null, null)]
        [DataRow("", null)]
        [DataRow("abc", null)]
        [DataRow("2023-02-29", null)]
        [DataRow("2024-13", null)]
        [DataRow("2024-02-29T10:00:00Z", null)]
        public void ConvertFhirDateToCqlDate_ElementConvertedBefore_GivesResultOfNewElement(string? text, string? expected)
        {
            var element = new Date(text);

            var first = Converter.Convert<CqlDate>(element);
            var second = Converter.Convert<CqlDate>(element);

            Assert.AreEqual(expected, Describe(first));
            Assert.AreEqual(expected, Describe(second));
            Assert.AreEqual(Converter.Convert<CqlDate>(new Date(text)), second);
        }

        [TestMethod]
        [DataRow("2024-02-29", "2024-02-29T00:00:00.000Z Millisecond offset 0:0")]
        [DataRow("0001-01-01", "0001-01-01T00:00:00.000Z Millisecond offset 0:0")]
        [DataRow(null, null)]
        [DataRow("abc", null)]
        public void ConvertFhirDateToCqlDateTime_ElementConvertedBefore_GivesResultOfNewElement(string? text, string? expected)
        {
            var element = new Date(text);

            var first = Converter.Convert<CqlDateTime>(element);
            var second = Converter.Convert<CqlDateTime>(element);

            Assert.AreEqual(expected, Describe(first));
            Assert.AreEqual(expected, Describe(second));
            Assert.AreEqual(Converter.Convert<CqlDateTime>(new Date(text)), second);
        }

        [TestMethod]
        [DataRow("2024")]
        [DataRow("2024-02")]
        public void ConvertFhirDateToCqlDateTime_DateWithoutDay_ThrowsOnEveryConversion(string text)
        {
            var element = new Date(text);

            var first = Assert.ThrowsExactly<ArgumentException>(() => Converter.Convert<CqlDateTime>(element));
            var second = Assert.ThrowsExactly<ArgumentException>(() => Converter.Convert<CqlDateTime>(element));

            Assert.AreEqual(first.Message, second.Message);
            Assert.AreEqual(0, HeldCount(element, HeldDateTimeOfDate));
        }

        [TestMethod]
        [DataRow("00:00:00", null, "00:00:00 Second")]
        [DataRow("23:59:59", null, "23:59:59 Second")]
        [DataRow("10:30:15.1", null, "10:30:15.100 Millisecond")]
        [DataRow("10:30:15.123", null, "10:30:15.123 Millisecond")]
        [DataRow("10:00:00", "h", "10 Hour")]
        [DataRow("10:30:00", "min", "10:30 Minute")]
        [DataRow("10:30:15", "s", "10:30:15 Second")]
        [DataRow("10:30:15.123", "ms", "10:30:15.123 Millisecond")]
        [DataRow("10:30:15", "d", "10:30:15 Second")]
        [DataRow(null, null, null)]
        [DataRow("", null, null)]
        [DataRow("abc", null, null)]
        [DataRow("24:00:00", null, null)]
        [DataRow("10:30:15Z", null, null)]
        public void ConvertFhirTimeToCqlTime_ElementConvertedBefore_GivesResultOfNewElement(
            string? text, string? declaredPrecision, string? expected)
        {
            var element = NewTime(text, declaredPrecision);

            var first = Converter.Convert<CqlTime>(element);
            var second = Converter.Convert<CqlTime>(element);

            Assert.AreEqual(expected, Describe(first));
            Assert.AreEqual(expected, Describe(second));
            Assert.AreEqual(Converter.Convert<CqlTime>(NewTime(text, declaredPrecision)), second);
        }

        [TestMethod]
        [DataRow("2024-02-29T10:30:15Z", "2024-02-29T10:30:15.000Z Millisecond offset 0:0")]
        [DataRow("2024-02-29T10:30:15.123+02:00", "2024-02-29T10:30:15.123+02:00 Millisecond offset 2:0")]
        [DataRow("2024-02-29T10:30:15-09:30", "2024-02-29T10:30:15.000-09:30 Millisecond offset -9:-30")]
        [DataRow(null, null)]
        public void ConvertInstantToCqlDateTime_ElementConvertedBefore_GivesResultOfNewElement(string? text, string? expected)
        {
            var element = new Instant { JsonValue = text };

            var first = Converter.Convert<CqlDateTime>(element);
            var second = Converter.Convert<CqlDateTime>(element);

            Assert.AreEqual(expected, Describe(first));
            Assert.AreEqual(expected, Describe(second));
            Assert.AreEqual(Converter.Convert<CqlDateTime>(new Instant { JsonValue = text }), second);
        }

        [TestMethod]
        [DataRow("abc")]
        [DataRow("2024-02-29")]
        [DataRow("2024-02-29T10:30:15")]
        public void ConvertInstantToCqlDateTime_InvalidText_ThrowsOnEveryConversion(string text)
        {
            var element = new Instant { JsonValue = text };

            var first = Assert.Throws<Exception>(() => Converter.Convert<CqlDateTime>(element));
            var second = Assert.Throws<Exception>(() => Converter.Convert<CqlDateTime>(element));

            Assert.AreEqual(first.GetType(), second.GetType());
            Assert.AreEqual(first.Message, second.Message);
            Assert.AreEqual(0, HeldCount(element, HeldDateTimeOfInstant));
        }

        [TestMethod]
        public void ConvertFhirDateTimeToCqlDateTime_ValueThatIsNotText_ThrowsOnEveryConversion()
        {
            var element = new FhirDateTime { JsonValue = 5 };

            var first = Assert.Throws<Exception>(() => Converter.Convert<CqlDateTime>(element));
            var second = Assert.Throws<Exception>(() => Converter.Convert<CqlDateTime>(element));

            Assert.AreEqual(first.GetType(), second.GetType());
            Assert.AreEqual(first.Message, second.Message);
        }

        [TestMethod]
        public void ConvertFhirDateTimeToCqlDateTime_PrecisionExtensionThatIsNotACode_ThrowsOnEveryConversion()
        {
            var element = new FhirDateTime("2024-02-29T10:30:15Z");
            Converter.Convert<CqlDateTime>(element);
            element.AddExtension(TimePrecisionExtensionUrl, new Code { JsonValue = 3 });

            var first = Assert.Throws<Exception>(() => Converter.Convert<CqlDateTime>(element));
            var second = Assert.Throws<Exception>(() => Converter.Convert<CqlDateTime>(element));

            Assert.AreEqual(first.GetType(), second.GetType());
            Assert.AreEqual(first.Message, second.Message);
        }

        [TestMethod]
        public void GetDeclaredTimePrecision_SeveralPrecisionExtensions_FirstOneDecides()
        {
            var element = new FhirDateTime("2024-02-29T10:30:15Z");
            element.AddExtension("http://example.org/other", new Code("h"));
            element.AddExtension(TimePrecisionExtensionUrl, new FhirString("h"));
            element.AddExtension(TimePrecisionExtensionUrl, new Code("min"));

            var converted = Converter.Convert<CqlDateTime>(element);

            // The first extension with the URL holds a string, which declares no precision.
            Assert.AreEqual("2024-02-29T10:30:15Z Second offset 0:0", Describe(converted));
        }

        #endregion

        #region Null and invalid values hold nothing

        [TestMethod]
        public void Convert_NullElement_ReturnsNull()
        {
            Assert.IsNull(Converter.Convert<CqlDateTime>(null));
            Assert.IsNull(Converter.Convert<CqlDate>(null));
            Assert.IsNull(Converter.Convert<CqlTime>(null));
        }

        [TestMethod]
        public void Convert_ElementWithoutValue_ReturnsNullAndHoldsNothing()
        {
            var dateTime = new FhirDateTime();
            var date = new Date();
            var time = new Time();
            var instant = new Instant();

            Assert.IsNull(Converter.Convert<CqlDateTime>(dateTime));
            Assert.IsNull(Converter.Convert<CqlDate>(date));
            Assert.IsNull(Converter.Convert<CqlTime>(time));
            Assert.IsNull(Converter.Convert<CqlDateTime>(instant));

            Assert.AreEqual(0, HeldCount(dateTime, HeldDateTimeOfDateTime));
            Assert.AreEqual(0, HeldCount(date, HeldDateOfDate));
            Assert.AreEqual(0, HeldCount(time, HeldTimeOfTime));
            Assert.AreEqual(0, HeldCount(instant, HeldDateTimeOfInstant));
        }

        [TestMethod]
        public void Convert_InvalidText_ReturnsNullAndHoldsNothing()
        {
            var dateTime = new FhirDateTime("abc");
            var date = new Date("abc");
            var time = new Time("abc");

            Assert.IsNull(Converter.Convert<CqlDateTime>(dateTime));
            Assert.IsNull(Converter.Convert<CqlDate>(date));
            Assert.IsNull(Converter.Convert<CqlTime>(time));

            Assert.AreEqual(0, HeldCount(dateTime, HeldDateTimeOfDateTime));
            Assert.AreEqual(0, HeldCount(date, HeldDateOfDate));
            Assert.AreEqual(0, HeldCount(time, HeldTimeOfTime));
        }

        [TestMethod]
        public void ConvertFhirDateTimeToCqlDateTime_InvalidTextCorrected_ConvertsCorrectedValue()
        {
            var element = new FhirDateTime("abc");
            Assert.IsNull(Converter.Convert<CqlDateTime>(element));

            element.Value = "2024-02-29T10:30:15Z";

            Assert.AreEqual("2024-02-29T10:30:15Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));
        }

        [TestMethod]
        public void ConvertPeriodToInterval_BoundaryAbsent_GivesNullBoundary()
        {
            var period = new Period { StartElement = new FhirDateTime("2024-02-29T10:30:15Z") };

            var first = Converter.Convert<CqlInterval<CqlDateTime>>(period);
            var second = Converter.Convert<CqlInterval<CqlDateTime>>(period);

            Assert.IsNotNull(first);
            Assert.IsNotNull(second);
            Assert.IsNull(first.high);
            Assert.IsNull(second.high);
            Assert.AreEqual(first.low, second.low);
        }

        #endregion

        #region The held value is used

        [TestMethod]
        public void Convert_ElementConvertedBefore_ReturnsHeldValue()
        {
            var dateTime = new FhirDateTime("2024-02-29T10:30:15Z");
            var date = new Date("2024-02-29");
            var time = new Time("10:30:15");
            var instant = new Instant(new DateTimeOffset(2024, 2, 29, 10, 30, 15, TimeSpan.FromHours(2)));

            Assert.AreSame(Converter.Convert<CqlDateTime>(dateTime), Converter.Convert<CqlDateTime>(dateTime));
            Assert.AreSame(Converter.Convert<CqlDate>(dateTime), Converter.Convert<CqlDate>(dateTime));
            Assert.AreSame(Converter.Convert<CqlDate>(date), Converter.Convert<CqlDate>(date));
            Assert.AreSame(Converter.Convert<CqlDateTime>(date), Converter.Convert<CqlDateTime>(date));
            Assert.AreSame(Converter.Convert<CqlTime>(time), Converter.Convert<CqlTime>(time));
            Assert.AreSame(Converter.Convert<CqlDateTime>(instant), Converter.Convert<CqlDateTime>(instant));

            Assert.AreEqual(1, HeldCount(dateTime, HeldDateTimeOfDateTime));
            Assert.AreEqual(1, HeldCount(date, HeldDateOfDate));
            Assert.AreEqual(1, HeldCount(date, HeldDateTimeOfDate));
            Assert.AreEqual(1, HeldCount(time, HeldTimeOfTime));
            Assert.AreEqual(1, HeldCount(instant, HeldDateTimeOfInstant));
        }

        [TestMethod]
        public void ConvertFhirDate_BothTargetTypes_HoldsOneValuePerTargetType()
        {
            var date = new Date("2024-02-29");

            var asDate = Converter.Convert<CqlDate>(date);
            var asDateTime = Converter.Convert<CqlDateTime>(date);

            Assert.AreEqual("2024-02-29 Day", Describe(asDate));
            Assert.AreEqual("2024-02-29T00:00:00.000Z Millisecond offset 0:0", Describe(asDateTime));
            Assert.AreSame(asDate, Converter.Convert<CqlDate>(date));
            Assert.AreSame(asDateTime, Converter.Convert<CqlDateTime>(date));
        }

        [TestMethod]
        public void ConvertPeriodToInterval_BoundariesConvertedBefore_UsesHeldValues()
        {
            var period = new Period(new FhirDateTime("2024-02-29T10:30:15Z"), new FhirDateTime("2024-03-01T10:30:15Z"));
            var low = Converter.Convert<CqlDateTime>(period.StartElement);
            var high = Converter.Convert<CqlDateTime>(period.EndElement);

            var interval = Converter.Convert<CqlInterval<CqlDateTime>>(period);

            Assert.IsNotNull(interval);
            Assert.AreSame(low, interval.low);
            Assert.AreSame(high, interval.high);
        }

        [TestMethod]
        public void ConvertParameterToCqlDateTime_ValueConvertedBefore_UsesHeldValue()
        {
            var value = new FhirDateTime("2024-02-29T10:30:15Z");
            var parameter = new Parameters.ParameterComponent { Name = "p", Value = value };
            var held = Converter.Convert<CqlDateTime>(value);

            Assert.AreSame(held, Converter.Convert<CqlDateTime>(parameter));
        }

        #endregion

        #region A changed element is converted again

        [TestMethod]
        public void ConvertFhirDateTimeToCqlDateTime_ValueChanged_ConvertsNewValue()
        {
            const string original = "2024-02-29T10:30:15Z";
            var element = new FhirDateTime(original);
            Assert.AreEqual("2024-02-29T10:30:15Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));

            element.Value = "2025-01-01T00:00:00+02:00";
            Assert.AreEqual("2025-01-01T00:00:00+02:00 Second offset 2:0", Describe(Converter.Convert<CqlDateTime>(element)));
            Assert.AreEqual("2025-01-01 Day", Describe(Converter.Convert<CqlDate>(element)));

            element.JsonValue = "2026";
            Assert.AreEqual("2026 Year offset -:-", Describe(Converter.Convert<CqlDateTime>(element)));

            // The same string instance as the first value.
            element.Value = original;
            Assert.AreEqual("2024-02-29T10:30:15Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));

            element.Value = "abc";
            Assert.IsNull(Converter.Convert<CqlDateTime>(element));

            element.Value = null;
            Assert.IsNull(Converter.Convert<CqlDateTime>(element));
        }

        [TestMethod]
        public void ConvertFhirDateTimeToCqlDateTime_PrecisionExtensionChanged_ConvertsWithNewPrecision()
        {
            var element = new FhirDateTime("2024-02-29T10:00:00Z");
            Assert.AreEqual("2024-02-29T10:00:00Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));

            element.AddExtension(TimePrecisionExtensionUrl, new Code("h"));
            Assert.AreEqual("2024-02-29T10Z Hour offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));

            var code = (Code)element.Extension[0].Value!;
            code.Value = "min";
            Assert.AreEqual("2024-02-29T10:00Z Minute offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));

            element.Extension[0].Value = new Code("s");
            Assert.AreEqual("2024-02-29T10:00:00Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));

            element.Extension[0].Url = "http://example.org/other";
            Assert.AreEqual("2024-02-29T10:00:00Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));

            element.Extension[0].Url = TimePrecisionExtensionUrl;
            element.Extension.Clear();
            Assert.AreEqual("2024-02-29T10:00:00Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));
        }

        [TestMethod]
        public void ConvertFhirTimeToCqlTime_ValueOrPrecisionExtensionChanged_ConvertsNewValue()
        {
            var element = new Time("10:30:15");
            Assert.AreEqual("10:30:15 Second", Describe(Converter.Convert<CqlTime>(element)));

            element.Value = "11:00:00";
            Assert.AreEqual("11:00:00 Second", Describe(Converter.Convert<CqlTime>(element)));

            element.AddExtension(TimePrecisionExtensionUrl, new Code("h"));
            Assert.AreEqual("11 Hour", Describe(Converter.Convert<CqlTime>(element)));

            element.RemoveExtension(TimePrecisionExtensionUrl);
            Assert.AreEqual("11:00:00 Second", Describe(Converter.Convert<CqlTime>(element)));
        }

        [TestMethod]
        public void ConvertFhirDate_ValueChanged_ConvertsNewValueForBothTargetTypes()
        {
            var element = new Date("2024-02-29");
            Assert.AreEqual("2024-02-29 Day", Describe(Converter.Convert<CqlDate>(element)));
            Assert.AreEqual("2024-02-29T00:00:00.000Z Millisecond offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));

            element.Value = "2025-03-01";

            Assert.AreEqual("2025-03-01 Day", Describe(Converter.Convert<CqlDate>(element)));
            Assert.AreEqual("2025-03-01T00:00:00.000Z Millisecond offset 0:0", Describe(Converter.Convert<CqlDateTime>(element)));
        }

        [TestMethod]
        public void ConvertInstantToCqlDateTime_ValueChanged_ConvertsNewValue()
        {
            var element = new Instant(new DateTimeOffset(2024, 2, 29, 10, 30, 15, TimeSpan.Zero));
            var first = Converter.Convert<CqlDateTime>(element);
            Assert.AreEqual("2024-02-29T10:30:15.000Z Millisecond offset 0:0", Describe(first));

            // The same point in time with another offset is another CQL value.
            element.Value = new DateTimeOffset(2024, 2, 29, 12, 30, 15, TimeSpan.FromHours(2));
            Assert.AreEqual("2024-02-29T12:30:15.000+02:00 Millisecond offset 2:0", Describe(Converter.Convert<CqlDateTime>(element)));

            element.JsonValue = "2025-01-01T00:00:00.5-05:00";
            Assert.AreEqual("2025-01-01T00:00:00.500-05:00 Millisecond offset -5:0", Describe(Converter.Convert<CqlDateTime>(element)));

            // An equal value that was set again is the same source, so the held value is used.
            element.Value = new DateTimeOffset(2024, 2, 29, 10, 30, 15, TimeSpan.Zero);
            var again = Converter.Convert<CqlDateTime>(element);
            element.Value = new DateTimeOffset(2024, 2, 29, 10, 30, 15, TimeSpan.Zero);
            Assert.AreSame(again, Converter.Convert<CqlDateTime>(element));
            Assert.AreEqual(Describe(first), Describe(again));
        }

        [TestMethod]
        public void Convert_ValueChangedManyTimes_HoldsOneValue()
        {
            var dateTime = new FhirDateTime("2024-01-01T00:00:00Z");
            var date = new Date("2024-01-01");
            var time = new Time("00:00:00");
            var instant = new Instant(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));

            for (var day = 1; day <= 20; day++)
            {
                dateTime.Value = $"2024-01-{day:00}T00:00:00Z";
                date.Value = $"2024-01-{day:00}";
                time.Value = $"00:00:{day:00}";
                instant.Value = new DateTimeOffset(2024, 1, day, 0, 0, 0, TimeSpan.Zero);

                Assert.AreEqual(day, Converter.Convert<CqlDateTime>(dateTime)?.Value.Day);
                Assert.AreEqual(day, Converter.Convert<CqlDate>(date)?.Value.Day);
                Assert.AreEqual(day, Converter.Convert<CqlDateTime>(date)?.Value.Day);
                Assert.AreEqual(day, Converter.Convert<CqlTime>(time)?.Value.Second);
                Assert.AreEqual(day, Converter.Convert<CqlDateTime>(instant)?.Value.Day);
            }

            Assert.AreEqual(1, HeldCount(dateTime, HeldDateTimeOfDateTime));
            Assert.AreEqual(1, HeldCount(date, HeldDateOfDate));
            Assert.AreEqual(1, HeldCount(date, HeldDateTimeOfDate));
            Assert.AreEqual(1, HeldCount(time, HeldTimeOfTime));
            Assert.AreEqual(1, HeldCount(instant, HeldDateTimeOfInstant));
        }

        #endregion

        #region Several converters

        [TestMethod]
        [DataRow("2024-02-29T10:30:15", null)]
        [DataRow("2024-02-29T10:30:15Z", "2024-02-29T10:30:15Z Second offset 0:0")]
        [DataRow("2024-02-29T10:30:15+02:00", "2024-02-29T10:30:15+02:00 Second offset 2:0")]
        [DataRow("2024-02-29", "2024-02-29 Day offset -:-")]
        public void ConvertFhirDateTimeToCqlDateTime_ConvertersWithDifferentDefaultOffsets_GiveTheSameValue(string text, string? expected)
        {
            Assert.AreNotSame(Converter, ConverterWithDefaultOffset);

            // Each converter on a new element, which holds nothing.
            Assert.AreEqual(expected, Describe(Converter.Convert<CqlDateTime>(new FhirDateTime(text))));
            Assert.AreEqual(expected, Describe(ConverterWithDefaultOffset.Convert<CqlDateTime>(new FhirDateTime(text))));

            // Both converters on one element, in either order.
            var element = new FhirDateTime(text);
            Assert.AreEqual(expected, Describe(Converter.Convert<CqlDateTime>(element)));
            Assert.AreEqual(expected, Describe(ConverterWithDefaultOffset.Convert<CqlDateTime>(element)));

            var other = new FhirDateTime(text);
            var held = ConverterWithDefaultOffset.Convert<CqlDateTime>(other);
            Assert.AreEqual(expected, Describe(held));
            Assert.AreEqual(expected, Describe(Converter.Convert<CqlDateTime>(other)));

            // The conversion reads the element only, so the value one converter left is the value of the other.
            Assert.AreSame(held, Converter.Convert<CqlDateTime>(other));
        }

        #endregion

        #region Copies

        [TestMethod]
        public void DeepCopy_ElementThatHoldsAValue_CopyConvertsItsOwnValue()
        {
            var original = new FhirDateTime("2024-02-29T10:30:15Z");
            var held = Converter.Convert<CqlDateTime>(original);

            var copy = (FhirDateTime)original.DeepCopy();

            Assert.IsTrue(copy.IsExactly(original));
            Assert.AreEqual(held, Converter.Convert<CqlDateTime>(copy));
            Assert.AreEqual(1, HeldCount(copy, HeldDateTimeOfDateTime));

            copy.Value = "2025-01-01T00:00:00Z";

            Assert.AreEqual("2025-01-01T00:00:00Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(copy)));
            Assert.AreSame(held, Converter.Convert<CqlDateTime>(original));
            Assert.AreEqual(1, HeldCount(copy, HeldDateTimeOfDateTime));
            Assert.AreEqual(1, HeldCount(original, HeldDateTimeOfDateTime));
        }

        [TestMethod]
        public void CopyTo_TargetWithAnotherValue_TargetConvertsCopiedValue()
        {
            var source = new FhirDateTime("2024-02-29T10:30:15Z");
            var target = new FhirDateTime("2025-01-01T00:00:00Z");
            Converter.Convert<CqlDateTime>(source);
            Assert.AreEqual("2025-01-01T00:00:00Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(target)));

            source.CopyTo(target);

            Assert.AreEqual("2024-02-29T10:30:15Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(target)));
            Assert.AreEqual("2024-02-29T10:30:15Z Second offset 0:0", Describe(Converter.Convert<CqlDateTime>(source)));
        }

        [TestMethod]
        public void DeepCopy_ResourceWhoseElementsHoldValues_CopyConvertsToEqualValues()
        {
            var patient = new Patient { BirthDate = "1980-05-17", Deceased = new FhirDateTime("2024-02-29T10:30:15+02:00") };
            var birthDate = Converter.Convert<CqlDate>(patient.BirthDateElement);
            var deceased = Converter.Convert<CqlDateTime>(patient.Deceased);

            var copy = (Patient)patient.DeepCopy();

            Assert.AreEqual(birthDate, Converter.Convert<CqlDate>(copy.BirthDateElement));
            Assert.AreEqual(deceased, Converter.Convert<CqlDateTime>(copy.Deceased));
        }

        #endregion

        #region Serialization and comparison

        [TestMethod]
        public void Serialize_ResourceWhoseElementsHoldValues_GivesTheSameOutput()
        {
            Patient NewPatient()
            {
                var patient = new Patient
                {
                    Id = "p",
                    BirthDate = "1980-05-17",
                    Deceased = new FhirDateTime("2024-02-29T10:00:00+02:00"),
                    Meta = new Meta { LastUpdated = new DateTimeOffset(2024, 2, 29, 10, 30, 15, TimeSpan.Zero) }
                };
                patient.Deceased.AddExtension(TimePrecisionExtensionUrl, new Code("h"));
                patient.Extension.Add(new Extension("http://example.org/time", new Time("10:30:15")));
                return patient;
            }

            var options = new JsonSerializerOptions().ForFhir(ModelInfo.ModelInspector);
            var untouched = NewPatient();
            var converted = NewPatient();
            var before = JsonSerializer.Serialize(converted, options);

            Assert.IsNotNull(Converter.Convert<CqlDate>(converted.BirthDateElement));
            Assert.IsNotNull(Converter.Convert<CqlDateTime>(converted.BirthDateElement));
            Assert.IsNotNull(Converter.Convert<CqlDateTime>(converted.Deceased));
            Assert.IsNotNull(Converter.Convert<CqlDateTime>(converted.Meta!.LastUpdatedElement));
            Assert.IsNotNull(Converter.Convert<CqlTime>(converted.Extension[0].Value));

            Assert.AreEqual(before, JsonSerializer.Serialize(converted, options));
            Assert.AreEqual(JsonSerializer.Serialize(untouched, options), JsonSerializer.Serialize(converted, options));
            Assert.IsTrue(converted.IsExactly(untouched));
            Assert.IsTrue(untouched.IsExactly(converted));
        }

        #endregion

        #region The annotations of the Firely SDK

        [TestMethod]
        public void Find_AnnotationsThatAreNotAList_FindsTheHeldValue()
        {
            var element = new FhirDateTime("2024-02-29T10:30:15Z");
            var converted = Converter.Convert<CqlDateTime>(element);
            Assert.IsTrue(element.TryToSystemDateTime(out var parsed));
            var source = new FhirTypeConverter.ParsedValue<FhirSystemDateTime>(parsed!, DeclaredPrecision: null);
            var otherSource = new FhirTypeConverter.ParsedValue<FhirSystemDateTime>(parsed!, DateTimePrecision.Hour);
            var annotations = element.Annotations(HeldDateTimeOfDateTime).Concat([new object(), "another annotation"]);
            Assert.IsNotInstanceOfType<IReadOnlyList<object>>(annotations);

            var found = FhirTypeConverter.HeldValue<FhirTypeConverter.ParsedValue<FhirSystemDateTime>, CqlDateTime>
                .Find(annotations, source, out var heldCount);
            var foundForOtherSource = FhirTypeConverter.HeldValue<FhirTypeConverter.ParsedValue<FhirSystemDateTime>, CqlDateTime>
                .Find(annotations, otherSource, out var heldCountForOtherSource);

            Assert.IsNotNull(found);
            Assert.AreSame(converted, found.Value);
            Assert.AreEqual(1, heldCount);
            Assert.IsNull(foundForOtherSource);
            Assert.AreEqual(1, heldCountForOtherSource);
        }

        [TestMethod]
        public void Annotations_AnnotationAddedAfterwards_ListHandedOutBeforeStaysAsItWas()
        {
            // HeldValue reads the list of annotations while other threads may add theirs. That is safe as long
            // as the Firely SDK stores a new list for every change and leaves a list it handed out alone.
            var element = new FhirDateTime("2024-02-29T10:30:15Z");
            element.AddAnnotation("first");
            var before = element.Annotations(typeof(string));
            var snapshot = before.ToArray();

            element.AddAnnotation("second");
            var afterAdd = element.Annotations(typeof(string));
            element.RemoveAnnotations(typeof(string));

            CollectionAssert.AreEqual(snapshot, before.ToArray());
            CollectionAssert.AreEqual(new object[] { "first", "second" }, afterAdd.ToArray());
            Assert.AreEqual(0, element.Annotations(typeof(string)).Count());
        }

        #endregion

        #region Several threads

        [TestMethod]
        public void Convert_ManyThreadsOnOneElement_AllGetTheValueOfANewElement()
        {
            const int threads = 16;
            const int elements = 100;

            for (var i = 0; i < elements; i++)
            {
                var text = $"2024-{(i % 12) + 1:00}-{(i % 28) + 1:00}T10:30:15+02:00";
                var dateText = text[..10];
                var timeText = $"10:{i % 60:00}:15";
                var dateTime = new FhirDateTime(text);
                var date = new Date(dateText);
                var time = new Time(timeText);
                var instant = new Instant { JsonValue = text };

                // Each element is parsed here, so that every thread reads the same parsed value and the
                // results can be compared exactly. Convert_ManyThreadsOnElementsNotParsedBefore covers the rest.
                Assert.IsTrue(dateTime.TryToSystemDateTime(out _));
                Assert.IsTrue(date.TryToSystemDate(out _));
                Assert.IsTrue(time.TryToSystemTime(out _));
                Assert.IsNotNull(instant.Value);

                var expectedDateTime = Converter.Convert<CqlDateTime>(new FhirDateTime(text));
                var expectedDate = Converter.Convert<CqlDate>(new Date(dateText));
                var expectedDateAsDateTime = Converter.Convert<CqlDateTime>(new Date(dateText));
                var expectedTime = Converter.Convert<CqlTime>(new Time(timeText));
                Assert.IsNotNull(expectedDateTime);
                Assert.IsNotNull(expectedDate);
                Assert.IsNotNull(expectedDateAsDateTime);
                var expectedInstant = Converter.Convert<CqlDateTime>(new Instant { JsonValue = text });
                Assert.IsNotNull(expectedTime);
                Assert.IsNotNull(expectedInstant);

                using var barrier = new Barrier(threads);
                var results = new (CqlDateTime?, CqlDate?, CqlDate?, CqlDateTime?, CqlTime?, CqlDateTime?)[threads];
                var workers = Enumerable.Range(0, threads).Select(t => new Thread(() =>
                {
                    // Half of the threads use the converter with another default offset.
                    var converter = t % 2 == 0 ? Converter : ConverterWithDefaultOffset;
                    barrier.SignalAndWait();
                    results[t] = (
                        converter.Convert<CqlDateTime>(dateTime),
                        converter.Convert<CqlDate>(dateTime),
                        converter.Convert<CqlDate>(date),
                        converter.Convert<CqlDateTime>(date),
                        converter.Convert<CqlTime>(time),
                        converter.Convert<CqlDateTime>(instant));
                })).ToArray();

                foreach (var worker in workers) worker.Start();
                foreach (var worker in workers) worker.Join();

                foreach (var result in results)
                {
                    Assert.AreEqual(expectedDateTime, result.Item1);
                    Assert.AreEqual(expectedDate, result.Item2);
                    Assert.AreEqual(expectedDate, result.Item3);
                    Assert.AreEqual(expectedDateAsDateTime, result.Item4);
                    Assert.AreEqual(expectedTime, result.Item5);
                    Assert.AreEqual(expectedInstant, result.Item6);
                }

                // Threads that converted at the same time may each have left a value, all for the same source.
                HeldCount(dateTime, HeldDateTimeOfDateTime).Should().BeInRange(1, threads);
                HeldCount(date, HeldDateOfDate).Should().BeInRange(1, threads);
                HeldCount(date, HeldDateTimeOfDate).Should().BeInRange(1, threads);
                HeldCount(time, HeldTimeOfTime).Should().BeInRange(1, threads);
                HeldCount(instant, HeldDateTimeOfInstant).Should().BeInRange(1, threads);

                // The next conversion uses the first of them and removes the others.
                var afterwards = Converter.Convert<CqlDateTime>(dateTime);
                Assert.AreEqual(expectedDateTime, afterwards);
                results.Select(result => result.Item1).Should().Contain(held => ReferenceEquals(held, afterwards));
                Assert.AreEqual(expectedDate, Converter.Convert<CqlDate>(date));
                Assert.AreEqual(expectedDateAsDateTime, Converter.Convert<CqlDateTime>(date));
                Assert.AreEqual(expectedTime, Converter.Convert<CqlTime>(time));
                Assert.AreEqual(expectedInstant, Converter.Convert<CqlDateTime>(instant));

                Assert.AreEqual(1, HeldCount(dateTime, HeldDateTimeOfDateTime));
                Assert.AreEqual(1, HeldCount(date, HeldDateOfDate));
                Assert.AreEqual(1, HeldCount(date, HeldDateTimeOfDate));
                Assert.AreEqual(1, HeldCount(time, HeldTimeOfTime));
                Assert.AreEqual(1, HeldCount(instant, HeldDateTimeOfInstant));
                Assert.AreSame(afterwards, ConverterWithDefaultOffset.Convert<CqlDateTime>(dateTime));
            }
        }

        [TestMethod]
        public void Convert_ManyThreadsOnElementsNotParsedBefore_NoThreadGetsAnotherValue()
        {
            const int threads = 8;
            const int elements = 2000;

            var texts = Enumerable.Range(0, elements)
                .Select(i => $"2024-{(i % 12) + 1:00}-{(i % 28) + 1:00}T10:{i % 60:00}:15+02:00")
                .ToArray();
            var dateTimes = texts.Select(text => new FhirDateTime(text)).ToArray();
            var dates = texts.Select(text => new Date(text[..10])).ToArray();
            var times = texts.Select(text => new Time(text[11..19])).ToArray();
            var instants = texts.Select(text => new Instant { JsonValue = text }).ToArray();
            var results = new (CqlDateTime?, CqlDate?, CqlTime?, CqlDateTime?)[threads][];

            using var barrier = new Barrier(threads);
            var workers = Enumerable.Range(0, threads).Select(t => new Thread(() =>
            {
                var mine = results[t] = new (CqlDateTime?, CqlDate?, CqlTime?, CqlDateTime?)[elements];
                barrier.SignalAndWait();
                for (var i = 0; i < elements; i++)
                {
                    mine[i] = (
                        valueOrNull(() => Converter.Convert<CqlDateTime>(dateTimes[i])),
                        valueOrNull(() => Converter.Convert<CqlDate>(dates[i])),
                        valueOrNull(() => Converter.Convert<CqlTime>(times[i])),
                        valueOrNull(() => Converter.Convert<CqlDateTime>(instants[i])));
                }
            })).ToArray();

            // The first parse of an element by the Firely SDK is not atomic. A thread that reads while another
            // thread parses can get no parsed value from the SDK: the conversion then returns null or throws a
            // NullReferenceException, with or without a held value. Both count as "no value" here.
            static T? valueOrNull<T>(Func<T?> convert) where T : class
            {
                try
                {
                    return convert();
                }
                catch (NullReferenceException)
                {
                    return null;
                }
            }

            foreach (var worker in workers) worker.Start();
            foreach (var worker in workers) worker.Join();

            for (var i = 0; i < elements; i++)
            {
                var expectedDateTime = Converter.Convert<CqlDateTime>(new FhirDateTime(texts[i]));
                var expectedDate = Converter.Convert<CqlDate>(new Date(texts[i][..10]));
                var expectedTime = Converter.Convert<CqlTime>(new Time(texts[i][11..19]));
                var expectedInstant = Converter.Convert<CqlDateTime>(new Instant { JsonValue = texts[i] });
                Assert.IsNotNull(expectedDateTime);
                Assert.IsNotNull(expectedDate);
                Assert.IsNotNull(expectedTime);
                Assert.IsNotNull(expectedInstant);

                // Any value that a thread did get is the value of a new element.
                foreach (var ofThread in results)
                {
                    var (dateTime, date, time, instant) = ofThread[i];
                    if (dateTime is not null) Assert.AreEqual(expectedDateTime, dateTime);
                    if (date is not null) Assert.AreEqual(expectedDate, date);
                    if (time is not null) Assert.AreEqual(expectedTime, time);
                    if (instant is not null) Assert.AreEqual(expectedInstant, instant);
                }

                // A thread that got no value left nothing behind: the element converts to its value afterwards.
                Assert.AreEqual(expectedDateTime, Converter.Convert<CqlDateTime>(dateTimes[i]));
                Assert.AreEqual(expectedDate, Converter.Convert<CqlDate>(dates[i]));
                Assert.AreEqual(expectedTime, Converter.Convert<CqlTime>(times[i]));
                Assert.AreEqual(expectedInstant, Converter.Convert<CqlDateTime>(instants[i]));

                // A second conversion leaves one held value, whatever the threads left.
                Converter.Convert<CqlDateTime>(dateTimes[i]);
                Converter.Convert<CqlDate>(dates[i]);
                Converter.Convert<CqlTime>(times[i]);
                Converter.Convert<CqlDateTime>(instants[i]);
                Assert.AreEqual(1, HeldCount(dateTimes[i], HeldDateTimeOfDateTime));
                Assert.AreEqual(1, HeldCount(dates[i], HeldDateOfDate));
                Assert.AreEqual(1, HeldCount(times[i], HeldTimeOfTime));
                Assert.AreEqual(1, HeldCount(instants[i], HeldDateTimeOfInstant));
            }
        }

        [TestMethod]
        public void Convert_ManyThreadsOnElementsOfOneBundle_AllGetTheValueOfANewElement()
        {
            var bundle = new Bundle();
            for (var i = 0; i < 500; i++)
            {
                var start = new FhirDateTime($"2024-{(i % 12) + 1:00}-{(i % 28) + 1:00}T08:00:00Z");
                var end = new FhirDateTime($"2024-{(i % 12) + 1:00}-{(i % 28) + 1:00}T09:{i % 60:00}:00Z");
                Assert.IsTrue(start.TryToSystemDateTime(out _));
                Assert.IsTrue(end.TryToSystemDateTime(out _));
                bundle.Entry.Add(new Bundle.EntryComponent { Resource = new Encounter { Period = new Period(start, end) } });
            }

            var expected = bundle.Entry
                .Select(entry => ((Encounter)entry.Resource!).Period!)
                .Select(period => Converter.Convert<CqlInterval<CqlDateTime>>(
                    new Period(new FhirDateTime(period.Start), new FhirDateTime(period.End))))
                .ToArray();

            Parallel.For(0, 64, new ParallelOptions { MaxDegreeOfParallelism = 16 }, _ =>
            {
                for (var i = 0; i < bundle.Entry.Count; i++)
                {
                    var interval = Converter.Convert<CqlInterval<CqlDateTime>>(((Encounter)bundle.Entry[i].Resource!).Period);
                    Assert.IsNotNull(interval);
                    Assert.AreEqual(expected[i]!.low, interval.low);
                    Assert.AreEqual(expected[i]!.high, interval.high);
                }
            });
        }

        #endregion
    }
}
