/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;
using M = Hl7.Fhir.Model;

namespace CoreTests
{
    using TypeConverter = Hl7.Cql.Conversion.TypeConverter;

    /// <summary>
    /// The boundaries of CQL intervals in FHIR Range and Period values.
    /// </summary>
    /// <remarks>
    /// Every quotation is from Using CQL with FHIR, continuous build (HL7/cql-ig at e9622bc), Conformance
    /// Requirement 4.3 (FHIR Type Mapping), section "Interval Boundaries".
    /// </remarks>
    [TestClass]
    [TestCategory("UnitTest")]
    public class FhirTypeConverterIntervalBoundaryTests
    {
        private const string Source = "Using CQL with FHIR, continuous build e9622bc, Conformance Requirement 4.3, \"Interval Boundaries\": ";

        private const string PresentIsClosed = "When a boundary is present, it is inclusive (closed).";

        private const string AbsentRangeBoundIsOpen =
            "In a `Range` (and a `RatioRange`), a missing `low` or `high` is unknown, so it is an open null boundary.";

        private const string AbsentPeriodStartIsOpen =
            "In a `Period`, a missing `start` is unknown, so it is an open null boundary.";

        private const string AbsentPeriodEndIsClosed =
            "A missing `end` means the period continues indefinitely, so it is a closed null boundary.";

        private const string UnknownPeriodEndIsOpen =
            "Open, null: Absent, with a data-absent-reason extension with a `code` of `unknown`";

        private const string ClosedNullIsExtreme =
            "Closed, null: The minimum value of the point type for a low boundary, or the maximum value of the point type for a high boundary";

        private const string OpenIsStepped =
            "Open, non-null: The successor of `x` for a low boundary, or the predecessor of `x` for a high boundary";

        private const string DataAbsentReasonUrl = "http://hl7.org/fhir/StructureDefinition/data-absent-reason";

        private const string Unknown = "no value, data-absent-reason unknown";

        private static readonly JsonSerializerOptions FhirJson = new JsonSerializerOptions().ForFhir(ModelInfo.ModelInspector);

        private static readonly TypeConverter Converter = FhirTypeConverter.Create(ModelInfo.ModelInspector);

        /// <summary>
        /// One boundary of an interval: how it is written in CQL, what FHIR value it is written as, and what that
        /// FHIR value is read back as.
        /// </summary>
        /// <param name="Value">The boundary value, or <see langword="null"/>.</param>
        /// <param name="Closed">Whether the boundary is closed.</param>
        /// <param name="Fhir">The text of the FHIR bound by <see cref="Describe(M.DataType)"/>; <see langword="null"/> when it is absent.</param>
        /// <param name="ReadValue">The boundary value read back.</param>
        /// <param name="ReadClosed">Whether the boundary read back is closed.</param>
        /// <param name="Rule">The sentence of the IG that gives the FHIR value.</param>
        private sealed record Boundary<T>(T? Value, bool Closed, string? Fhir, T? ReadValue, bool ReadClosed, string Rule);

        public sealed record Case(string Name, object Interval, Type FhirType, string? Low, string? High, object ReadBack, string Rules)
        {
            public override string ToString() => Name;
        }

        private static IEnumerable<Case> Cases<T>(string pointType, Type fhirType, Boundary<T>[] lows, Boundary<T>[] highs) =>
            from low in lows
            from high in highs
            select new Case(
                $"{pointType} {(low.Closed ? "[" : "(")}{low.Value?.ToString() ?? "null"}, {high.Value?.ToString() ?? "null"}{(high.Closed ? "]" : ")")}",
                new CqlInterval<T>(low.Value, high.Value, low.Closed, high.Closed),
                fhirType,
                low.Fhir,
                high.Fhir,
                new CqlInterval<T>(low.ReadValue, high.ReadValue, low.ReadClosed, high.ReadClosed),
                $"{Source}low: {low.Rule} high: {high.Rule}");

        // Bound values are inclusive, so `inner` is what each open boundary with a value steps to.
        private static IEnumerable<Case> RangeCases<T>(
            string pointType,
            (T Value, T Inner, T Extreme) low, (string Value, string Inner, string Extreme) fhirLow,
            (T Value, T Inner, T Extreme) high, (string Value, string Inner, string Extreme) fhirHigh)
        {
            return Cases(pointType, typeof(M.Range), boundaries(low, fhirLow), boundaries(high, fhirHigh));

            static Boundary<T>[] boundaries((T Value, T Inner, T Extreme) cql, (string Value, string Inner, string Extreme) fhir) =>
            [
                new(cql.Value, true, fhir.Value, cql.Value, true, PresentIsClosed),
                new(cql.Value, false, fhir.Inner, cql.Inner, true, OpenIsStepped),
                new(default, true, fhir.Extreme, cql.Extreme, true, ClosedNullIsExtreme),
                new(default, false, null, default, false, AbsentRangeBoundIsOpen),
            ];
        }

        private static IEnumerable<Case> PeriodCases<T>(
            string pointType,
            (T Value, T Inner, T Minimum) low, (string Value, string Inner, string Minimum) fhirLow,
            (T Value, T Inner) high, (string Value, string Inner) fhirHigh) where T : class =>
            Cases<T>(pointType, typeof(Period),
            [
                new(low.Value, true, fhirLow.Value, low.Value, true, PresentIsClosed),
                new(low.Value, false, fhirLow.Inner, low.Inner, true, OpenIsStepped),
                new(null, true, fhirLow.Minimum, low.Minimum, true, ClosedNullIsExtreme),
                new(null, false, null, null, false, AbsentPeriodStartIsOpen),
            ],
            [
                new(high.Value, true, fhirHigh.Value, high.Value, true, PresentIsClosed),
                new(high.Value, false, fhirHigh.Inner, high.Inner, true, OpenIsStepped),
                new(null, true, null, null, true, AbsentPeriodEndIsClosed),
                new(null, false, Unknown, null, false, UnknownPeriodEndIsOpen),
            ]);

        private static IEnumerable<Case> AllCases() =>
        [
            .. RangeCases<int?>("Integer",
                (1, 2, int.MinValue), ("1 '1' precision 0", "2 '1' precision 0", "-2147483648 '1' precision 0"),
                (10, 9, int.MaxValue), ("10 '1' precision 0", "9 '1' precision 0", "2147483647 '1' precision 0")),
            .. RangeCases<long?>("Long",
                (1L, 2L, long.MinValue), ("1 '1' precision 0", "2 '1' precision 0", "-9223372036854775808 '1' precision 0"),
                (5000000000L, 4999999999L, long.MaxValue), ("5000000000 '1' precision 0", "4999999999 '1' precision 0", "9223372036854775807 '1' precision 0")),
            .. RangeCases<decimal?>("Decimal",
                (1.0m, 1.00000001m, -99999999999999999999.99999999m), ("1.0 '1' precision 1", "1.00000001 '1' precision 8", "-99999999999999999999.99999999 '1' precision 8"),
                (1.40m, 1.39999999m, 99999999999999999999.99999999m), ("1.40 '1' precision 2", "1.39999999 '1' precision 8", "99999999999999999999.99999999 '1' precision 8")),
            .. QuantityCases(),
            .. PeriodCases<CqlDate>("Date",
                (new(2024, 1, 1), new(2024, 1, 2), new(1, 1, 1)), ("2024-01-01", "2024-01-02", "0001-01-01"),
                (new(2025, 1, 1), new(2024, 12, 31)), ("2025-01-01", "2024-12-31")),
            .. PeriodCases<CqlDateTime>("DateTime",
                (new(2024, 1, 1, 0, 0, 0, 0, 0, 0), new(2024, 1, 1, 0, 0, 0, 1, 0, 0), new(1, 1, 1, 0, 0, 0, 0, 0, 0)),
                ("2024-01-01T00:00:00.000Z", "2024-01-01T00:00:00.001Z", "0001-01-01T00:00:00.000Z"),
                (new(2025, 1, 1, 0, 0, 0, 0, 0, 0), new(2024, 12, 31, 23, 59, 59, 999, 0, 0)),
                ("2025-01-01T00:00:00.000Z", "2024-12-31T23:59:59.999Z")),
            .. PeriodCases<CqlTime>("Time",
                (new(10, 30, 0, 0, null, null), new(10, 30, 0, 1, null, null), new(0, 0, 0, 0, null, null)),
                ("0001-01-01T10:30:00.000Z", "0001-01-01T10:30:00.001Z", "0001-01-01T00:00:00.000Z"),
                (new(16, 45, null, null, null, null), new(16, 44, null, null, null, null)),
                ("0001-01-01T16:45:00Z precision min", "0001-01-01T16:44:00Z precision min")),
        ];

        // The limit of a Quantity takes the unit of the other boundary, so it depends on the pair. It is read back as
        // the closed null.
        private static IEnumerable<Case> QuantityCases() =>
            RangeCases<CqlQuantity>("Quantity",
                    (new(1.0m, "mg"), new(1.00000001m, "mg"), null!), ("1.0 'mg'", "1.00000001 'mg'", "-99999999999999999999.99999999 'mg'"),
                    (new(1.4m, "mg"), new(1.39999999m, "mg"), null!), ("1.4 'mg'", "1.39999999 'mg'", "99999999999999999999.99999999 'mg'"))
                .Select(c => c.Interval is CqlInterval<CqlQuantity> { low: null, high: null }
                    ? c with
                    {
                        Low = c.Low?.Replace("mg", "1"),
                        High = c.High?.Replace("mg", "1")
                    }
                    : c);

        private static IEnumerable<object[]> Matrix() => AllCases().Select(c => new object[] { c });

        private static IEnumerable<object[]> ClosedNullIntervals() =>
            AllCases().Where(c => c.Name.EndsWith("[null, null]", StringComparison.Ordinal)).Select(c => new object[] { c });

        [TestMethod]
        public void Matrix_HasEveryCombinationOfEveryPointType()
        {
            var cases = AllCases().ToList();

            Assert.AreEqual(7 * 16, cases.Select(c => c.Name).Distinct().Count());
            Assert.AreEqual(7, ClosedNullIntervals().Count());
        }

        [TestMethod]
        [DynamicData(nameof(Matrix))]
        public void Interval_IsWrittenToFhir(Case @case)
        {
            var fhir = (M.DataType)Converter.Convert(@case.Interval, @case.FhirType)!;

            var (low, high) = Bounds(fhir);
            Assert.AreEqual(@case.Low, Describe(low), @case.Rules);
            Assert.AreEqual(@case.High, Describe(high), @case.Rules);
        }

        [TestMethod]
        [DynamicData(nameof(Matrix))]
        public void Interval_IsReadBackFromFhir(Case @case)
        {
            var fhir = Converter.Convert(@case.Interval, @case.FhirType)!;

            var readBack = Converter.Convert(fhir, @case.Interval.GetType());

            // The text of an interval has both values, at their own precision and unit, and both brackets.
            Assert.AreEqual(@case.ReadBack.ToString(), readBack!.ToString(), @case.Rules);
            Assert.AreEqual(true, FhirCqlContext.WithDataSource().Operators.Equivalent(@case.Interval, readBack), @case.Rules);
        }

        [TestMethod]
        [DynamicData(nameof(Matrix))]
        public void Interval_IsReadBackFromFhirJson(Case @case)
        {
            var parameters = new Parameters().Add("return", (M.DataType)Converter.Convert(@case.Interval, @case.FhirType)!);

            var parsed = JsonSerializer.Deserialize<Parameters>(JsonSerializer.Serialize(parameters, FhirJson), FhirJson)!;

            // A Range or Period without bounds is an empty element, which JSON leaves out.
            if (@case is { Low: null, High: null })
            {
                Assert.IsNull(parsed.Parameter.Single().Value);
                return;
            }

            var readBack = Converter.Convert(parsed.Parameter.Single(), @case.Interval.GetType());
            Assert.AreEqual(@case.ReadBack.ToString(), readBack!.ToString(), @case.Rules);
        }

        [TestMethod]
        [DynamicData(nameof(ClosedNullIntervals))]
        public void ClosedNullInterval_IsNotEmptyInFhir(Case @case)
        {
            var fhir = (M.DataType)Converter.Convert(@case.Interval, @case.FhirType)!;

            var (low, high) = Bounds(fhir);
            Assert.IsNotNull(low, Source + ClosedNullIsExtreme);
            Assert.AreEqual(@case.FhirType == typeof(Period), high is null, Source + AbsentPeriodEndIsClosed);
        }

        // Apart from a Quantity limit, a minimum or maximum is read back as that value, which the operators take as the
        // same point as the closed null it was written for.
        [TestMethod]
        [DynamicData(nameof(ClosedNullIntervals))]
        public void ClosedNullInterval_EqualsTheIntervalReadBack(Case @case)
        {
            var readBack = Converter.Convert(Converter.Convert(@case.Interval, @case.FhirType), @case.Interval.GetType());

            Assert.AreEqual(true, FhirCqlContext.WithDataSource().Operators.Equal(@case.Interval, readBack));
        }

        private static (M.DataType? Low, M.DataType? High) Bounds(M.DataType fhir) => fhir switch
        {
            M.Range range => (range.Low, range.High),
            Period period => (period.StartElement, period.EndElement),
            _ => throw new ArgumentOutOfRangeException(nameof(fhir))
        };

        /// <summary>
        /// The text of a bound with everything the converter writes on it, after checking that it is valid FHIR.
        /// </summary>
        private static string? Describe(M.DataType? bound)
        {
            switch (bound)
            {
                case null:
                    return null;

                case Quantity quantity:
                    Assert.AreEqual(Hl7.Fhir.ElementModel.Types.Quantity.UCUM, quantity.System);
                    var precision = (quantity.GetExtension(FhirTypeConverter.QuantityPrecisionExtensionUrl)?.Value as Integer)?.Value;
                    return FormattableString.Invariant($"{quantity.Value} '{quantity.Unit}'{(precision is null ? "" : $" precision {precision}")}");

                case FhirDateTime { Value: null } absent:
                    var extension = absent.Extension.Single();
                    Assert.AreEqual(DataAbsentReasonUrl, extension.Url);
                    return $"no value, data-absent-reason {((Code)extension.Value!).Value}";

                case FhirDateTime dateTime:
                    Assert.IsTrue(FhirDateTime.IsValidValue(dateTime.Value), $"Not a valid FHIR dateTime: {dateTime.Value}");
                    var timePrecision = (dateTime.GetExtension(FhirTypeConverter.TimePrecisionExtensionUrl)?.Value as Code)?.Value;
                    return dateTime.Value + (timePrecision is null ? "" : $" precision {timePrecision}");

                default:
                    throw new ArgumentOutOfRangeException(nameof(bound));
            }
        }

        /// <summary>"Closed, null: The minimum value of the point type for a low boundary, or the maximum value of the point type for a high boundary"</summary>
        [TestMethod]
        public void UnionWithTheMaximumInterval_IsARangeOverAllIntegers()
        {
            var operators = FhirCqlContext.WithDataSource().Operators;
            var union = operators.Union(
                operators.Interval((int?)null, null, true, true),
                operators.Interval(1, 10, true, true));

            var range = operators.Convert<M.Range>(union)!;

            Assert.AreEqual("-2147483648 '1' precision 0", Describe(range.Low), Source + ClosedNullIsExtreme);
            Assert.AreEqual("2147483647 '1' precision 0", Describe(range.High), Source + ClosedNullIsExtreme);
        }

        /// <summary>"Closed, null: The minimum value of the point type for a low boundary, or the maximum value of the point type for a high boundary"</summary>
        [TestMethod]
        public void Extremes_AreThoseOfTheOperators()
        {
            var operators = FhirCqlContext.WithDataSource().Operators;

            assertExtremes(operators.MinValue<int?>(), operators.MaxValue<int?>());
            assertExtremes(operators.MinValue<long?>(), operators.MaxValue<long?>());
            assertExtremes(operators.MinValue<decimal?>(), operators.MaxValue<decimal?>());
            assertExtremes(operators.MinValue<CqlQuantity>().value, operators.MaxValue<CqlQuantity>().value, new CqlInterval<CqlQuantity>(null, null, true, true));

            void assertExtremes<T>(T minimum, T maximum, object? interval = null)
            {
                var range = Converter.Convert<M.Range>(interval ?? new CqlInterval<T>(default, default, true, true))!;
                Assert.AreEqual(Convert.ToDecimal(minimum), range.Low!.Value);
                Assert.AreEqual(Convert.ToDecimal(maximum), range.High!.Value);
            }
        }

        /// <summary>"Closed, null: The minimum value of the point type for a low boundary"</summary>
        [TestMethod]
        [DataRow(14 * 60)]
        [DataRow(2 * 60)]
        [DataRow(-(5 * 60 + 30))]
        [DataRow(-12 * 60)]
        public void MinimumPeriodStart_IsValidUnderADefaultTimezoneOffset(int offsetMinutes)
        {
            var converter = FhirTypeConverter.Create(ModelInfo.ModelInspector, TimeSpan.FromMinutes(offsetMinutes));

            var dateTimes = converter.Convert<Period>(new CqlInterval<CqlDateTime>(null, null, true, true))!;
            var times = converter.Convert<Period>(new CqlInterval<CqlTime>(null, null, true, true))!;

            Assert.AreEqual("0001-01-01T00:00:00.000Z", Describe(dateTimes.StartElement), Source + ClosedNullIsExtreme);
            Assert.AreEqual("0001-01-01T00:00:00.000Z", Describe(times.StartElement), Source + ClosedNullIsExtreme);
            var readBack = converter.Convert<CqlInterval<CqlDateTime>>(dateTimes)!;
            Assert.AreEqual(CqlDateTime.MinValue, readBack.low);
            Assert.AreEqual(DateTimeOffset.MinValue, readBack.low.Value.DateTimeOffset);
            Assert.AreEqual(new CqlTime(0, 0, 0, 0, null, null), converter.Convert<CqlInterval<CqlTime>>(times)!.low);
        }

        /// <summary>"Closed, null: The minimum value of the point type for a low boundary, or the maximum value of the point type for a high boundary"</summary>
        [TestMethod]
        public void QuantityWithoutAUnit_GivesItsOtherBoundaryTheDefaultUnit()
        {
            var range = Converter.Convert<M.Range>(new CqlInterval<CqlQuantity>(new CqlQuantity(5m, null), null, true, true))!;

            Assert.AreEqual("5 '1'", Describe(range.Low));
            Assert.AreEqual("99999999999999999999.99999999 '1'", Describe(range.High), Source + ClosedNullIsExtreme);
        }

        /// <summary>
        /// "Closed, null: The minimum value of the point type for a low boundary, or the maximum value of the point type for a high boundary".
        /// Both bounds of the Range have the unit of the boundary with a value.
        /// </summary>
        [TestMethod]
        [DataRow(null, "'1'")]
        [DataRow("kg", "'kg'")]
        public void QuantityBoundaryWithAUnitAndNoValue_TakesTheUnitOfTheOtherBoundary(string? unit, string expected)
        {
            var noValue = new CqlQuantity(null, "mg");
            var value = new CqlQuantity(4m, unit);

            var toValue = Converter.Convert<M.Range>(new CqlInterval<CqlQuantity>(noValue, value, true, true))!;
            var fromValue = Converter.Convert<M.Range>(new CqlInterval<CqlQuantity>(value, noValue, true, true))!;

            Assert.AreEqual($"-99999999999999999999.99999999 {expected}", Describe(toValue.Low), Source + ClosedNullIsExtreme);
            Assert.AreEqual($"4 {expected}", Describe(toValue.High));
            Assert.AreEqual($"4 {expected}", Describe(fromValue.Low));
            Assert.AreEqual($"99999999999999999999.99999999 {expected}", Describe(fromValue.High), Source + ClosedNullIsExtreme);
        }

        /// <summary>
        /// A closed null boundary is the same point whatever the unit, also after a Range has carried it as a value in
        /// the unit of the other boundary.
        /// </summary>
        [TestMethod]
        [DataRow("kg", 7000, "g")]
        [DataRow("week", 100, "day")]
        [DataRow("h", 400, "min")]
        public void QuantityLimitReadBack_ComparesInAnyUnit(string unit, int value, string smallerUnit)
        {
            var operators = FhirCqlContext.WithDataSource().Operators;
            var point = new CqlQuantity(value, smallerUnit);
            var toMaximum = new CqlInterval<CqlQuantity>(new CqlQuantity(5m, unit), null, true, true);
            var fromMinimum = new CqlInterval<CqlQuantity>(null, new CqlQuantity(500m, unit), true, true);

            foreach (var interval in new[] { toMaximum, fromMinimum })
            {
                var readBack = Converter.Convert<CqlInterval<CqlQuantity>>(Converter.Convert<M.Range>(interval))!;

                Assert.AreEqual(true, operators.In(point, interval, null));
                Assert.AreEqual(true, operators.In(point, readBack, null));
            }
        }

        /// <summary>
        /// The IG does not say what an interval without points is written as. The bounds are written as they come out.
        /// </summary>
        [TestMethod]
        public void IntervalWithoutPoints_IsWrittenWithoutAnError()
        {
            var beyondMaximum = Converter.Convert<M.Range>(new CqlInterval<int?>(int.MaxValue, null, false, true))!;
            var crossing = Converter.Convert<M.Range>(new CqlInterval<CqlQuantity>(new CqlQuantity(1m, "mg"), new CqlQuantity(1m, "mg"), false, false))!;
            var pastLargestDecimal = Converter.Convert<M.Range>(new CqlInterval<decimal?>(decimal.MaxValue, decimal.MinValue, false, false))!;

            Assert.AreEqual(2147483648m, beyondMaximum.Low!.Value);
            Assert.AreEqual(2147483647m, beyondMaximum.High!.Value);
            Assert.AreEqual(1.00000001m, crossing.Low!.Value);
            Assert.AreEqual(0.99999999m, crossing.High!.Value);
            Assert.AreEqual(decimal.MaxValue, pastLargestDecimal.Low!.Value);
            Assert.AreEqual(decimal.MinValue, pastLargestDecimal.High!.Value);
        }

        /// <summary>"In a `Range` (and a `RatioRange`), a missing `low` or `high` is unknown, so it is an open null boundary."</summary>
        [TestMethod]
        [DataRow("Integer")]
        [DataRow("Long")]
        [DataRow("Decimal")]
        [DataRow("Quantity")]
        public void RangeBoundWithoutAValue_IsReadAsAnOpenNull(string pointType)
        {
            var range = new M.Range { Low = new Quantity { Unit = "mg" }, High = new Quantity { Unit = "mg" } };

            Assert.AreEqual("(, )", Converter.ConvertRangeToCqlInterval(range, pointType)!.ToString(), Source + AbsentRangeBoundIsOpen);
            Assert.AreEqual("(, )", Converter.ConvertRangeToCqlInterval(new M.Range(), pointType)!.ToString(), Source + AbsentRangeBoundIsOpen);
        }

        /// <summary>
        /// "In a `Period`, a missing `start` is unknown, so it is an open null boundary. A missing `end` means the period
        /// continues indefinitely, so it is a closed null boundary."
        /// </summary>
        [TestMethod]
        [DataRow("Date")]
        [DataRow("DateTime")]
        [DataRow("Time")]
        public void PeriodBoundaryWithoutAValue_IsReadByItsExtension(string pointType)
        {
            Assert.AreEqual("(, ]", read(new Period()), Source + AbsentPeriodStartIsOpen + " " + AbsentPeriodEndIsClosed);
            Assert.AreEqual("(, ]", read(new Period { StartElement = new FhirDateTime(), EndElement = new FhirDateTime() }), Source + AbsentPeriodEndIsClosed);
            Assert.AreEqual("(, )", read(new Period { StartElement = absent("unknown"), EndElement = absent("unknown") }), Source + UnknownPeriodEndIsOpen);
            Assert.AreEqual("(, ]", read(new Period { StartElement = absent("asked-declined"), EndElement = absent("asked-declined") }), Source + AbsentPeriodEndIsClosed);
            Assert.AreEqual("(, ]", read(new Period { EndElement = new() { Extension = [new Extension("http://example.org/x", new Code("unknown"))] } }), Source + AbsentPeriodEndIsClosed);

            string? read(Period period) => Converter.ConvertPeriodToCqlInterval(period, pointType)!.ToString();

            static FhirDateTime absent(string reason) => new() { Extension = [new Extension(DataAbsentReasonUrl, new Code(reason))] };
        }

        /// <summary>
        /// "`Interval[@2024-01-01, null)` as a `Period` with a `start` of `2024-01-01` and an `end` that has a
        /// `data-absent-reason` of `unknown`"
        /// </summary>
        [TestMethod]
        public void UnknownPeriodEnd_HasTheJsonOfAnElementWithoutAValue()
        {
            var period = Converter.Convert<Period>(new CqlInterval<CqlDate>(new CqlDate(2024, 1, 1), null, true, false))!;

            var json = JsonSerializer.Serialize(new Parameters().Add("return", period), FhirJson);

            Assert.AreEqual(
                """{"resourceType":"Parameters","parameter":[{"name":"return","valuePeriod":{"start":"2024-01-01","_end":{"extension":[{"url":"http://hl7.org/fhir/StructureDefinition/data-absent-reason","valueCode":"unknown"}]}}}]}""",
                json);
        }

        /// <summary>
        /// "The value of the cqlType extension SHALL be the fully qualified name of the type" (Conformance Requirement
        /// 4.3, item 2.1, in the same version of the IG).
        /// </summary>
        [TestMethod]
        [DataRow("Date", typeof(CqlInterval<CqlDate>))]
        [DataRow("DateTime", typeof(CqlInterval<CqlDateTime>))]
        [DataRow("Time", typeof(CqlInterval<CqlTime>))]
        [DataRow("Integer", typeof(CqlInterval<int?>))]
        [DataRow("Long", typeof(CqlInterval<long?>))]
        [DataRow("Decimal", typeof(CqlInterval<decimal?>))]
        [DataRow("Quantity", typeof(CqlInterval<CqlQuantity>))]
        public void PointTypeHint_CanBeQualifiedAndWrapped(string pointType, Type expected)
        {
            foreach (var hint in new[] { pointType, $"System.{pointType}", $"Interval<{pointType}>", $"Interval<System.{pointType}>" })
            {
                var converted = pointType is "Date" or "DateTime" or "Time"
                    ? Converter.ConvertPeriodToCqlInterval(new Period(), hint)
                    : Converter.ConvertRangeToCqlInterval(new M.Range(), hint);

                Assert.IsInstanceOfType(converted, expected, hint);
            }
        }

        /// <summary>
        /// "`FHIR.Period` with the Time values serialized as FHIR dateTime values with a date component of the minimum
        /// date (`@0001-01-01`)" (FHIR Type Mapping, in the same version of the IG). A Time has no timezone.
        /// </summary>
        [TestMethod]
        public void PeriodOfTimes_GivesTheTimeOfDayAsWritten()
        {
            var period = new Period { Start = "0001-01-01T10:30:00+02:00" };

            var interval = Converter.Convert<CqlInterval<CqlTime>>(period)!;

            Assert.AreEqual(new CqlTime(10, 30, 0, null, null, null), interval.low);
            Assert.AreEqual(true, interval.lowClosed);
        }

        /// <summary>"When a boundary is present, it is inclusive (closed)." A date has no Time to be that boundary.</summary>
        [TestMethod]
        [DataRow("2024-01-01", null)]
        [DataRow(null, "2024-01-02")]
        public void PeriodOfDates_IsNotAnIntervalOfTimes(string? start, string? end)
        {
            var period = new Period { Start = start, End = end };

            var error = Assert.ThrowsExactly<InvalidCastException>(() => Converter.ConvertPeriodToCqlInterval(period, "Interval<System.Time>"));

            StringAssert.Contains(error.Message, start ?? end);
        }
    }
}
