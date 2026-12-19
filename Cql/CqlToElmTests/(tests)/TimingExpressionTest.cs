/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;

namespace Hl7.Cql.CqlToElm.Test
{
    [TestClass]
    public class TimingExpressionTest : Base
    {
        [TestMethod]
        public void OnOrAfterMonthOf()
        {
            // https://cql.hl7.org/09-b-cqlreference.html#same-or-after-2
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[@2012-12-01, @2013-12-01] on or after month of @2012-11-15");
            var sameOrAfter = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<SameOrAfter>();
            sameOrAfter.Should().HaveType(SystemTypes.BooleanType);
            sameOrAfter.operand.Should().NotBeNull();
            sameOrAfter.operand.Should().HaveCount(2);
            sameOrAfter.precisionSpecified.Should().BeTrue();
            sameOrAfter.precision.Should().Be(DateTimePrecision.Month);
            sameOrAfter.operand[0].Should().HaveType(SystemTypes.DateType.ToIntervalType());
            sameOrAfter.operand[1].Should().HaveType(SystemTypes.DateType.ToIntervalType());
        }

        [TestMethod]
        public void Starts1DayOrLessOnOrAfter()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library IntervalTest version '1.0.0'

                define private Issue32: Interval[@2017-12-20T10:30:00, @2017-12-20T12:00:00] starts 1 day or less on or after day of start of Interval[@2017-12-20T11:00:00, @2017-12-21T21:00:00]
                """);

            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(And));
            var and = (And)library.statements[0].expression;
            Assert.AreEqual(SystemTypes.BooleanType, and.resultTypeSpecifier);
            Assert.IsNotNull(and.operand);
            Assert.AreEqual(2, and.operand.Length);
            Assert.IsInstanceOfType(and.operand[0], typeof(In));
            {
                var @in = (In)and.operand[0];
                Assert.AreEqual(SystemTypes.BooleanType, @in.resultTypeSpecifier);
                Assert.IsTrue(@in.precisionSpecified);
                Assert.IsNotNull(@in.precision);
                Assert.AreEqual(DateTimePrecision.Day, @in.precision);
                Assert.IsNotNull(@in.operand);
                Assert.AreEqual(2, @in.operand.Length);
                Assert.IsInstanceOfType(@in.operand[0], typeof(Start));
                {
                    var start = (Start)@in.operand[0];
                    Assert.AreEqual(SystemTypes.DateTimeType, start.resultTypeSpecifier);
                    Assert.IsNotNull(start.operand);
                    Assert.IsInstanceOfType(start.operand, typeof(Interval));
                    AssertIntervalType(start.operand.resultTypeSpecifier, SystemTypes.DateTimeType);
                    {
                        var interval = (Interval)start.operand;
                        Assert.IsTrue(interval.lowClosed);
                        Assert.IsTrue(interval.highClosed);
                        Assert.AreEqual("2017-12-20T10:30:00", interval.low.ToString());
                        Assert.AreEqual("2017-12-20T12:00:00", interval.high.ToString());
                    }
                }
                Assert.IsInstanceOfType(@in.operand[1], typeof(Interval));
                {
                    var interval = (Interval)@in.operand[1];
                    Assert.IsInstanceOfType(interval.low, typeof(Start));
                    {
                        var start = (Start)interval.low;
                        Assert.IsNotNull(start.operand);
                        Assert.IsInstanceOfType(start.operand, typeof(Interval));
                        {
                            var lowInterval = (Interval)start.operand;
                            Assert.IsTrue(lowInterval.lowClosed);
                            Assert.IsTrue(lowInterval.highClosed);
                            Assert.AreEqual("2017-12-20T11:00:00", lowInterval.low.ToString());
                            Assert.AreEqual("2017-12-21T21:00:00", lowInterval.high.ToString());
                        }
                    }
                    Assert.IsInstanceOfType(interval.high, typeof(Add));
                    {
                        var add = (Add)interval.high;
                        Assert.IsNotNull(add.operand);
                        Assert.AreEqual(2, add.operand.Length);
                        Assert.IsInstanceOfType(add.operand[0], typeof(Start));
                        {
                            var highStart = (Start)add.operand[0];
                            Assert.AreEqual(SystemTypes.DateTimeType, highStart.resultTypeSpecifier);
                            Assert.IsNotNull(highStart.operand);
                            Assert.IsInstanceOfType(highStart.operand, typeof(Interval));
                            {
                                var highInterval = (Interval)highStart.operand;
                                Assert.IsTrue(highInterval.lowClosed);
                                Assert.IsTrue(highInterval.highClosed);
                                Assert.AreEqual("2017-12-20T11:00:00", highInterval.low.ToString());
                                Assert.AreEqual("2017-12-21T21:00:00", highInterval.high.ToString());
                            }
                        }
                        Assert.IsInstanceOfType(add.operand[1], typeof(Quantity));
                        {
                            var quantity = (Quantity)add.operand[1];
                            Assert.AreEqual(1m, quantity.value);
                            Assert.AreEqual("day", quantity.unit);
                        }
                    }
                }

            }
            Assert.IsInstanceOfType(and.operand[1], typeof(Not));
            {
                var not = (Not)and.operand[1];
                Assert.IsNotNull(not.operand);
                Assert.IsInstanceOfType(not.operand, typeof(IsNull));
                {
                    var isNull = (IsNull)not.operand;
                    Assert.IsNotNull(isNull.operand);
                    Assert.IsInstanceOfType(isNull.operand, typeof(Start));
                    {
                        var start = (Start)isNull.operand;
                        Assert.IsNotNull(start.operand);
                        Assert.IsInstanceOfType(start.operand, typeof(Interval));
                        {
                            var interval = (Interval)start.operand;
                            Assert.IsTrue(interval.lowClosed);
                            Assert.IsTrue(interval.highClosed);
                            Assert.AreEqual("2017-12-20T11:00:00", interval.low.ToString());
                            Assert.AreEqual("2017-12-21T21:00:00", interval.high.ToString());
                        }
                    }
                }
            }
            var result = Run(and, library);
            Assert.AreEqual(true, result);
        }

        [TestMethod]
        public void Overlaps()
        {
            var library = CreateCqlToolkit(
                DisableListPromotion: false,
                DisableListDemotion: false
                ).MakeLibraryFromExpression("Interval[null, null] overlaps Interval[1, 10]");
            var overlaps = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Overlaps>();
            overlaps.Should().HaveType(SystemTypes.BooleanType);
            overlaps.operand.Should().NotBeNull();
            overlaps.operand.Should().HaveCount(2);
            overlaps.precisionSpecified.Should().BeFalse();
            overlaps.operand[0].Should().HaveType(SystemTypes.IntegerType.ToIntervalType());
            overlaps.operand[1].Should().HaveType(SystemTypes.IntegerType.ToIntervalType());
        }

        [TestMethod]
        public void TestOnOrAfterDateTrue()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[@2012-12-01, @2013-12-01] on or after month of @2012-11-15");
            var sameOrAfter = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<SameOrAfter>();
            var result = Run<bool?>(sameOrAfter, library);
            result.Should().BeTrue();
        }

        [TestMethod]
        public void TestOnOrBeforeDateTrue()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[@2012-10-01, @2012-11-01] on or before month of @2012-11-15");
            var sameOrBefore = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<SameOrBefore>();
            var result = Run<bool?>(sameOrBefore, library);
            result.Should().BeTrue();
        }

        [TestMethod]
        public void TestOnOrBeforeWithRelativeQuantity()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-11 7 days or less before @2025-07-18");
            var sameOrBefore = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            var result = Run<bool?>(sameOrBefore, library);
            result.Should().BeTrue();

            library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-11 7 days or less before @2025-07-19");
            sameOrBefore = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            result = Run<bool?>(sameOrBefore, library);
            result.Should().BeFalse();
        }

        [TestMethod]
        public void TestBeforeExclusive()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-10 before @2025-07-11");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Before>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestBeforeInclusive()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-10 on or before @2025-07-10");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<SameOrBefore>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestAfterExclusive()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-12 after @2025-07-11");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestAfterInclusive()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-11 on or after @2025-07-11");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<SameOrAfter>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestBeforeWithQuantityOffset()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-10 1 day before @2025-07-11");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<SameAs>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestAfterWithQuantityOffset()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-12 1 day after @2025-07-11");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<SameAs>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestBeforeWithMoreThan()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-09 more than 1 day before @2025-07-11");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Before>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestAfterWithMoreThan()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-13 more than 1 day after @2025-07-11");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestBeforeWithLessThan()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-11 less than 2 days before @2025-07-12");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestAfterWithLessThan()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-11 less than 2 days after @2025-07-10");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestBeforeWithOrLess()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-10 2 days or less before @2025-07-12");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestAfterWithOrLess()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2025-07-12 2 days or less after @2025-07-10");
            var expr = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            var result = Run<bool?>(expr, library);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void TestPointAfterIntervalKeepsThePointOperand()
        {
            // https://cql.hl7.org/09-b-cqlreference.html#after-1
            var library = CreateCqlToolkit().MakeLibraryFromExpression("11 after Interval[1, 10]");
            var after = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            after.operand.Should().HaveCount(2);
            after.operand[0].Should().NotBeOfType<Elm.Interval>();
            after.operand[0].Should().HaveType(SystemTypes.IntegerType);
            after.operand[1].Should().HaveType(SystemTypes.IntegerType.ToIntervalType());
            Run<bool?>(after, library).Should().BeTrue();
        }

        [TestMethod]
        public void TestIntervalAfterPointKeepsThePointOperand()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[1, 10] after 0");
            var after = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            after.operand.Should().HaveCount(2);
            after.operand[0].Should().HaveType(SystemTypes.IntegerType.ToIntervalType());
            after.operand[1].Should().NotBeOfType<Elm.Interval>();
            after.operand[1].Should().HaveType(SystemTypes.IntegerType);
            Run<bool?>(after, library).Should().BeTrue();
        }

        [TestMethod]
        public void TestPointBeforeIntervalKeepsThePointOperand()
        {
            // https://cql.hl7.org/09-b-cqlreference.html#before-1
            var library = CreateCqlToolkit().MakeLibraryFromExpression("0 before Interval[1, 10]");
            var before = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Before>();
            before.operand.Should().HaveCount(2);
            before.operand[0].Should().NotBeOfType<Elm.Interval>();
            before.operand[0].Should().HaveType(SystemTypes.IntegerType);
            before.operand[1].Should().HaveType(SystemTypes.IntegerType.ToIntervalType());
            Run<bool?>(before, library).Should().BeTrue();
        }

        [TestMethod]
        public void TestIntervalBeforePointKeepsThePointOperand()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[1, 10] before 11");
            var before = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Before>();
            before.operand.Should().HaveCount(2);
            before.operand[0].Should().HaveType(SystemTypes.IntegerType.ToIntervalType());
            before.operand[1].Should().NotBeOfType<Elm.Interval>();
            before.operand[1].Should().HaveType(SystemTypes.IntegerType);
            Run<bool?>(before, library).Should().BeTrue();
        }

        [TestMethod]
        public void TestPointInsideIntervalIsNotAfterIt()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("5 after Interval[1, 10]");
            var after = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            Run<bool?>(after, library).Should().BeFalse();
        }

        [TestMethod]
        public void TestNullPointAfterIntervalIsNull()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("(null as Integer) after Interval[1, 10]");
            var after = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            after.operand[0].Should().NotBeOfType<Elm.Interval>();
            after.operand[0].Should().HaveType(SystemTypes.IntegerType);
            Run<bool?>(after, library).Should().BeNull();
        }

        [TestMethod]
        public void TestNullPointBeforeIntervalIsNull()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("(null as Integer) before Interval[1, 10]");
            var before = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Before>();
            before.operand[0].Should().NotBeOfType<Elm.Interval>();
            before.operand[0].Should().HaveType(SystemTypes.IntegerType);
            Run<bool?>(before, library).Should().BeNull();
        }

        [TestMethod]
        public void TestDateAfterIntervalWithPrecision()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2024-01-02 after day of Interval[@2023-01-01, @2024-01-01]");
            var after = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            after.precisionSpecified.Should().BeTrue();
            after.precision.Should().Be(DateTimePrecision.Day);
            after.operand[0].Should().NotBeOfType<Elm.Interval>();
            after.operand[0].Should().HaveType(SystemTypes.DateType);
            after.operand[1].Should().HaveType(SystemTypes.DateType.ToIntervalType());
            Run<bool?>(after, library).Should().BeTrue();
        }

        [TestMethod]
        public void TestIntervalBeforeDateWithPrecision()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[@2023-01-01, @2024-01-01] before day of @2024-01-02");
            var before = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Before>();
            before.precisionSpecified.Should().BeTrue();
            before.precision.Should().Be(DateTimePrecision.Day);
            before.operand[0].Should().HaveType(SystemTypes.DateType.ToIntervalType());
            before.operand[1].Should().NotBeOfType<Elm.Interval>();
            before.operand[1].Should().HaveType(SystemTypes.DateType);
            Run<bool?>(before, library).Should().BeTrue();
        }

        [TestMethod]
        public void TestDateOfCoarserPrecisionAfterIntervalIsNull()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2024 after Interval[@2023-01-01, @2024-01-01]");
            var after = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            after.precisionSpecified.Should().BeFalse();
            Run<bool?>(after, library).Should().BeNull();
        }

        [TestMethod]
        public void TestIntervalOfCoarserPrecisionAfterDateIsNull()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[@2024, @2025] after @2024-01-01");
            var after = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<After>();
            after.precisionSpecified.Should().BeFalse();
            after.operand[1].Should().NotBeOfType<Elm.Interval>();
            Run<bool?>(after, library).Should().BeNull();
        }

        [TestMethod]
        public void TestDateOfCoarserPrecisionBeforeIntervalIsNull()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2024 before Interval[@2024-01-01, @2024-12-31]");
            var before = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Before>();
            before.precisionSpecified.Should().BeFalse();
            before.operand[0].Should().NotBeOfType<Elm.Interval>();
            Run<bool?>(before, library).Should().BeNull();
        }

        [TestMethod]
        public void TestIntervalBeforeDateOfCoarserPrecisionIsNull()
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[@2023-01-01, @2024-01-01] before @2024");
            var before = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Before>();
            before.precisionSpecified.Should().BeFalse();
            before.operand[1].Should().NotBeOfType<Elm.Interval>();
            Run<bool?>(before, library).Should().BeNull();
        }

        #region Within

        [DataTestMethod]
        [DataRow("@2020-01-01 within 3 days of start @2020-01-01", "Could not resolve call to operator Start with signature (Date)*")]
        [DataRow("5 within 3 days of end 5", "Could not resolve call to operator End with signature (Integer)*")]
        public void Within_Start_Or_End_Of_A_Point_Reports_Start_Or_End(string expression, string error)
        {
            CreateCqlToolkit().MakeLibraryFromExpression(expression, [error]);
        }

        [DataTestMethod]
        [DataRow("start", "Start")]
        [DataRow("end", "End")]
        public void Within_Start_Or_End_Of_A_Point_Still_Reports_The_Quantity(string keyword, string @operator)
        {
            CreateCqlToolkit().MakeLibraryFromExpression(
                $"5 within 123456789012345678901234567890 days of {keyword} 5",
                ["Quantity values must be representable exactly: *", $"Could not resolve call to operator {@operator} with signature (Integer)*"]);
        }

        [DataTestMethod]
        [DataRow("FHIR.dateTime { value: @2020-01-02T00:00:00.000Z }", false, DisplayName = "a dateTime alternative")]
        [DataRow(MarchToMay, false, DisplayName = "a Period starting two months later")]
        [DataRow("FHIR.Period { start: FHIR.dateTime { value: @2020-01-02T00:00:00.000Z } }", true, DisplayName = "a Period starting a day later")]
        public void Within_Start_Of_A_Choice_Evaluates_The_Start_Of_Its_Interval_Alternative(string effective, bool expected)
        {
            // A dateTime is not a Period, so the start is null and the "and B is not null" guard makes the phrase false.
            var (toolkit, library, result) = TranslatePeriodTiming($$"""
                define Result: @2020-01-01T00:00:00.000Z within 3 days of start (FHIR.MedicationAdministration { effective: {{effective}} }).effective
                """);

            result.Should().BeOfType<And>();
            EvaluatePeriodTiming(toolkit, library).Should().Be(expected);
        }

        [DataTestMethod]
        [DataRow("start", typeof(Start))]
        [DataRow("end", typeof(End))]
        public void Within_Start_Or_End_Of_A_Choice_Takes_The_Point_Of_Its_Interval_Alternative(string keyword, Type pointType)
        {
            // As 'start of' a choice does: MedicationAdministration.effective is a Choice<FHIR.dateTime, FHIR.Period>,
            // so its start is Start(FHIRHelpers.ToInterval(As(M.effective, FHIR.Period))), and is guarded as a point.
            var (_, _, result) = TranslatePeriodTiming($"""
                context Patient

                define Result: [MedicationAdministration] M where @2020-01-01T00:00:00.000Z within 3 days of {keyword} M.effective
                """);

            var and = result.Should().BeOfType<Query>().Which.where.Should().BeOfType<And>().Subject;
            var bounds = and.operand[0].Should().BeOfType<In>().Which.operand[1].Should().BeOfType<Elm.Interval>().Subject;
            var point = bounds.low.Should().BeOfType<Subtract>().Which.operand[0];
            point.Should().BeOfType(pointType);
            point.Should().HaveType(SystemTypes.DateTimeType);
            var toInterval = ((UnaryExpression)point).operand;
            ShouldBeToInterval(toInterval);
            ((FunctionRef)toInterval).operand[0].Should().BeOfType<As>();
            and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>();
        }

        // As the reference translator writes it: the start or end of the right operand is a point, so the closed
        // form is In(X, Interval[P - Q, P + Q]) and Not(IsNull(P)), with P = Start(B) or End(B).
        [DataTestMethod]
        [DataRow("start", "Interval[@2020-01-01, @2020-01-31]", true, DisplayName = "start of an interval")]
        [DataRow("end", "Interval[@2020-01-01, @2020-01-31]", false, DisplayName = "end of an interval")]
        [DataRow("start", "Interval(null as Date, @2020-01-31]", false, DisplayName = "null start of an interval")]
        [DataRow("end", "Interval[@2019-01-01, null as Date)", false, DisplayName = "null end of an interval")]
        [DataRow("start", "(null as Interval<Date>)", false, DisplayName = "start of a null interval")]
        public void Within_Start_Or_End_Of_An_Interval_Guards_Against_A_Null_Point(string keyword, string interval, bool expected)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression($"@2020-01-03 within 3 days of {keyword} {interval}");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            var @in = and.operand[0].Should().BeOfType<In>().Subject;
            var bounds = @in.operand[1].Should().BeOfType<Elm.Interval>().Subject;
            bounds.lowClosed.Should().BeTrue();
            bounds.highClosed.Should().BeTrue();
            var pointType = keyword == "start" ? typeof(Start) : typeof(End);
            bounds.low.Should().BeOfType<Subtract>().Which.operand[0].Should().BeOfType(pointType);
            bounds.high.Should().BeOfType<Add>().Which.operand[0].Should().BeOfType(pointType);
            var isNull = and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>().Subject;
            // IsNull takes Any, so the point may arrive cast to it.
            (isNull.operand is As { operand: { } cast } ? cast : isNull.operand).Should().BeOfType(pointType);
            // A null start or end gives null, inclusive boundaries, which membership reads as unbounded: the guard
            // makes the phrase false.
            Run<bool?>(and, library).Should().Be(expected);
        }

        [TestMethod]
        public void Properly_Within_Start_Of_An_Interval_Has_No_Guard()
        {
            // An open boundary that is null is unknown, so the membership itself is null.
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2020-01-03 properly within 3 days of start Interval(null as Date, @2020-01-31]");
            var @in = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            var bounds = @in.operand[1].Should().BeOfType<Elm.Interval>().Subject;
            bounds.lowClosed.Should().BeFalse();
            bounds.low.Should().BeOfType<Subtract>().Which.operand[0].Should().BeOfType<Start>();
            Run<bool?>(@in, library).Should().BeNull();
        }

        [TestMethod]
        public void Within_An_Interval_Widens_It_Without_A_Guard()
        {
            // An interval on the right is widened from its start to its end, as the reference translator does.
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2020-02-02 within 3 days of Interval[@2020-01-01, @2020-01-31]");
            var @in = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            var bounds = @in.operand[1].Should().BeOfType<Elm.Interval>().Subject;
            bounds.low.Should().BeOfType<Subtract>().Which.operand[0].Should().BeOfType<Start>();
            bounds.high.Should().BeOfType<Add>().Which.operand[0].Should().BeOfType<End>();
            Run<bool?>(@in, library).Should().BeTrue();
        }

        // An interval on the left, without 'starts' or 'ends', lies within the widened interval when it is included in
        // it: IncludedIn(A, Interval[...]), not the reference translator's In(A, ToList(Interval[...])), which asks
        // whether A equals the widened interval.
        private const string FifthToSixth = "Interval[@2020-01-05T00:00:00.000Z, @2020-01-06T00:00:00.000Z]";

        // The widened interval: Interval[Subtract(low point, Q), Add(high point, Q)], closed or open on both sides.
        private static void ShouldBeWidened(Expression interval, bool closed, Type lowPoint, Type highPoint)
        {
            var bounds = interval.Should().BeOfType<Elm.Interval>().Subject;
            bounds.lowClosed.Should().Be(closed);
            bounds.highClosed.Should().Be(closed);
            bounds.low.Should().BeOfType<Subtract>().Which.operand[0].Should().BeOfType(lowPoint);
            bounds.high.Should().BeOfType<Add>().Which.operand[0].Should().BeOfType(highPoint);
        }

        [DataTestMethod]
        [DataRow("Interval[@2020-01-02T00:00:00.000Z, @2020-01-04T00:00:00.000Z]", "within 3 days of", true, typeof(End), true, DisplayName = "W30: inside the widened interval")]
        [DataRow("Interval[@2020-01-02T00:00:00.000Z, @2020-01-09T00:00:00.000Z]", "within 3 days of", true, typeof(End), true, DisplayName = "W30: equal to the widened interval")]
        [DataRow("Interval[@2020-01-01T00:00:00.000Z, @2020-01-04T00:00:00.000Z]", "within 3 days of", true, typeof(End), false, DisplayName = "W30: starting before the widened interval")]
        [DataRow("Interval[@2020-01-03T00:00:00.000Z, @2020-01-07T00:00:00.000Z]", "properly within 3 days of start", false, typeof(Start), true, DisplayName = "W51: inside the open widened interval")]
        [DataRow("Interval[@2020-01-02T00:00:00.000Z, @2020-01-04T00:00:00.000Z]", "properly within 3 days of start", false, typeof(Start), false, DisplayName = "W51: on its excluded boundary")]
        public void An_Interval_Within_An_Interval_Is_Included_In_It(string interval, string phrase, bool closed, Type highPoint, bool expected)
        {
            // 'properly' opens the widened interval, as it does for a point; it does not make the inclusion proper.
            var library = CreateCqlToolkit().MakeLibraryFromExpression($"{interval} {phrase} {FifthToSixth}");
            var includedIn = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<IncludedIn>();
            includedIn.operand[0].Should().BeOfType<Elm.Interval>();
            ShouldBeWidened(includedIn.operand[1], closed, typeof(Start), highPoint);
            Run<bool?>(includedIn, library).Should().Be(expected);
        }

        [DataTestMethod]
        [DataRow("within 3 days of @2020-01-05T00:00:00.000Z", typeof(Elm.DateTime), true, DisplayName = "W34: within a point")]
        [DataRow("within 3 days of (null as DateTime)", typeof(As), false, DisplayName = "W34: within a null point")]
        [DataRow("occurs within 3 days of end " + FifthToSixth, typeof(End), true, DisplayName = "W35: occurs within the end of an interval")]
        public void An_Interval_Within_A_Point_Is_Included_In_The_Guarded_Interval(string phrase, Type pointType, bool expected)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression($"Interval[@2020-01-04T00:00:00.000Z, @2020-01-07T00:00:00.000Z] {phrase}");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            ShouldBeWidened(and.operand[0].Should().BeOfType<IncludedIn>().Which.operand[1], closed: true, pointType, pointType);
            var isNull = and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>().Subject;
            // IsNull takes Any, so the point may arrive cast to it.
            var guarded = isNull.operand is As { operand: { } cast } && pointType.IsInstanceOfType(cast) ? cast : isNull.operand;
            guarded.Should().BeOfType(pointType);
            Run<bool?>(and, library).Should().Be(expected);
        }

        [TestMethod]
        public void An_Interval_Starting_Within_An_Interval_Takes_Its_Start()
        {
            // W31: 'starts' reduces the interval on the left to a point, so membership stays In.
            var library = CreateCqlToolkit().MakeLibraryFromExpression($"Interval[@2020-01-03T00:00:00.000Z, @2020-02-01T00:00:00.000Z] starts within 3 days of {FifthToSixth}");
            var @in = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            @in.operand[0].Should().BeOfType<Start>();
            Run<bool?>(@in, library).Should().BeTrue();
        }

        [TestMethod]
        public void A_List_Within_A_Point_Is_Not_Taken_As_An_Interval()
        {
            // W62: a list on the left is demoted to its single element, a point, so membership stays In.
            var library = CreateCqlToolkit().MakeLibraryFromExpression("{ @2020-01-04T00:00:00.000Z } within 3 days of @2020-01-05T00:00:00.000Z");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            var @in = and.operand[0].Should().BeOfType<In>().Subject;
            @in.operand[0].Should().BeOfType<SingletonFrom>();
            ShouldBeWidened(@in.operand[1], closed: true, typeof(Elm.DateTime), typeof(Elm.DateTime));
            and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>();
            Run<bool?>(and, library).Should().BeTrue();
        }

        #endregion

        #region A quantity of the default unit '1'

        [DataTestMethod]
        [DataRow("5 within 3 of 4", true)]
        [DataRow("8 within 3 of 4", false)]
        [DataRow("5 properly within 3 of 4", true)]
        [DataRow("5.5 within 3 of 4.0", true)]
        [DataRow("5 within 3 of Interval[1, 4]", true)]
        [DataRow("5 3 or less before 6", true)]
        [DataRow("2 3 or less before 6", false)]
        [DataRow("7 less than 3 after 6", true)]
        [DataRow("5 less than 3 after 6", false)]
        public void A_Number_Moved_By_A_Quantity_Without_A_Unit_Evaluates(string expression, bool expected)
        {
            // A quantity without a unit has the default unit '1' (CQL 1.5.3, Appendix B, Types, "Quantity"); the number
            // is converted to a quantity of that unit, so the phrase compares like units.
            var toolkit = CreateCqlToolkit();
            var library = toolkit.MakeLibrary($"""
                library DefaultUnit version '1.0.0'

                define Result: {expression}
                """);
            using var invoker = toolkit.CreateLibrarySetInvoker();
            invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(), library.VersionedLibraryIdentifier!, "Result")
                   .Should().Be(expected);
        }

        [DataTestMethod]
        [DataRow("FHIR.dateTime { value: @2020-01-02T00:00:00.000Z } 3 before @2020-01-05T00:00:00.000Z")]
        [DataRow("FHIR.dateTime { value: @2020-01-02T00:00:00.000Z } within 3 of @2020-01-05T00:00:00.000Z")]
        [DataRow("@2020-01-02T00:00:00.000Z within 3 of FHIR.dateTime { value: @2020-01-05T00:00:00.000Z }")]
        [DataRow("@2020-01-02T00:00:00.000Z 3 before (FHIR.MedicationAdministration { effective: FHIR.dateTime { value: @2020-01-05T00:00:00.000Z } }).effective")]
        [DataRow("@2020-01-02T00:00:00.000Z within 3 of (FHIR.MedicationAdministration { effective: FHIR.dateTime { value: @2020-01-05T00:00:00.000Z } }).effective")]
        public void A_FHIR_Date_Or_Time_Moved_By_A_Quantity_Without_A_Unit_Is_An_Error(string expression)
        {
            var library = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary($"""
                library DefaultUnit version '1.0.0'

                using FHIR version '4.0.1'

                include FHIRHelpers version '4.0.1'

                define Result: {expression}
                """, "A date or time cannot be moved by the quantity 3 '1'*");
            library.GetErrors().Should().ContainSingle();
        }

        #endregion

        #region Start and end of a FHIR Period

        private const string MarchToMay = "FHIR.Period { start: FHIR.dateTime { value: @2020-03-01T00:00:00.000Z }, end: FHIR.dateTime { value: @2020-05-01T00:00:00.000Z } }";

        // A FHIR library that defines Result, translated without errors, with the toolkit that translated it.
        private static (CqlToolkit Toolkit, Library Library, Expression Result) TranslatePeriodTiming(string definitions)
        {
            var toolkit = CreateCqlToolkit().AddFHIRHelpers();
            var library = toolkit.MakeLibrary($"""
                library PeriodTiming version '1.0.0'

                using FHIR version '4.0.1'

                include FHIRHelpers version '4.0.1'

                {definitions}
                """);
            return (toolkit, library, library.ShouldDefine<ExpressionDef>("Result").expression);
        }

        // Compiles the library translated by TranslatePeriodTiming and evaluates Result.
        private static object? EvaluatePeriodTiming(CqlToolkit toolkit, Library library)
        {
            using var invoker = toolkit.CreateLibrarySetInvoker();
            return invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(), library.VersionedLibraryIdentifier!, "Result");
        }

        private static void ShouldBeToInterval(Expression expression)
        {
            var toInterval = expression.Should().BeOfType<FunctionRef>().Subject;
            toInterval.libraryName.Should().Be("FHIRHelpers");
            toInterval.name.Should().Be("ToInterval");
        }

        // The Period is converted with FHIRHelpers.ToInterval before its start or end is taken, as the reference
        // translator does: In(End(FHIRHelpers.ToInterval(E.period)), "Measurement Period").
        private static void ShouldTakeThePointOfTheConvertedPeriod(Expression point, bool start)
        {
            point.Should().BeOfType(start ? typeof(Start) : typeof(End));
            point.Should().HaveType(SystemTypes.DateTimeType);
            ShouldBeToInterval(((UnaryExpression)point).operand);
        }

        [DataTestMethod]
        [DataRow("starts during", true, typeof(In))]
        [DataRow("ends during", false, typeof(In))]
        [DataRow("starts included in", true, typeof(In))]
        [DataRow("ends properly included in", false, typeof(ProperIn))]
        public void Starts_Or_Ends_During_Converts_A_Fhir_Period(string phrase, bool starts, Type operatorType)
        {
            var (toolkit, library, result) = TranslatePeriodTiming($"define Result: {MarchToMay} {phrase} Interval[@2020-01-01T00:00:00.000Z, @2020-04-01T00:00:00.000Z]");

            result.Should().BeOfType(operatorType);
            var operand = ((BinaryExpression)result).operand[0];
            ShouldTakeThePointOfTheConvertedPeriod(operand, starts);
            // The Period starts in March and ends in May, so only its start lies in January to April.
            EvaluatePeriodTiming(toolkit, library).Should().Be(starts);
        }

        [DataTestMethod]
        [DataRow("during", false)]
        [DataRow("properly included in", true)]
        public void A_Fhir_Period_During_An_Interval_Is_Included_In_It(string phrase, bool properly)
        {
            // As the reference translator has it: IncludedIn(FHIRHelpers.ToInterval(E.period), ...), not In.
            var (toolkit, library, result) = TranslatePeriodTiming($"define Result: {MarchToMay} {phrase} Interval[@2020-01-01T00:00:00.000Z, @2020-12-31T00:00:00.000Z]");

            var operand = properly
                ? result.Should().BeOfType<ProperIncludedIn>().Which.operand[0]
                : result.Should().BeOfType<IncludedIn>().Which.operand[0];
            ShouldBeToInterval(operand);
            EvaluatePeriodTiming(toolkit, library).Should().Be(true);
        }

        [DataTestMethod]
        [DataRow("Interval[@2020-03-31T00:00:00.000Z, @2020-04-30T00:00:00.000Z]", true, DisplayName = "W76: inside the widened interval")]
        [DataRow("Interval[@2020-03-31T00:00:00.000Z, @2020-03-31T00:00:00.000Z]", false, DisplayName = "W76: ending after the widened interval")]
        public void A_Fhir_Period_Within_An_Interval_Is_Included_In_It(string interval, bool expected)
        {
            // The Period is converted, then included in the widened interval: IncludedIn(FHIRHelpers.ToInterval(P), ...).
            var (toolkit, library, result) = TranslatePeriodTiming($"define Result: {MarchToMay} within 30 days of {interval}");

            var includedIn = result.Should().BeOfType<IncludedIn>().Subject;
            ShouldBeToInterval(includedIn.operand[0]);
            ShouldBeWidened(includedIn.operand[1], closed: true, typeof(Start), typeof(End));
            EvaluatePeriodTiming(toolkit, library).Should().Be(expected);
        }

        // A Period in a phrase with a quantity offset is reduced to a point as an interval is: on the left to its end
        // before, or its start after, the other operand; on the right to its start before, or its end after, it.
        // In(End(FHIRHelpers.ToInterval(P)), Interval[B - 3 days, B]).
        [DataTestMethod]
        [DataRow($"{MarchToMay} 3 days or less before @2020-05-02T00:00:00.000Z", false, true)]
        [DataRow($"{MarchToMay} less than 3 days before @2020-05-10T00:00:00.000Z", false, false)]
        [DataRow($"@2020-02-27T00:00:00.000Z 3 days or less before {MarchToMay}", true, true)]
        [DataRow($"@2020-05-02T00:00:00.000Z less than 3 days after {MarchToMay}", false, true)]
        public void A_Fhir_Period_With_A_Quantity_Offset_Takes_Its_Start_Or_End(string expression, bool start, bool expected)
        {
            var (toolkit, library, result) = TranslatePeriodTiming($"define Result: {expression}");

            var @in = (result is And and ? and.operand[0] : result).Should().BeOfType<In>().Subject;
            if (expression.StartsWith("FHIR.Period"))
                ShouldTakeThePointOfTheConvertedPeriod(@in.operand[0], start);
            else
            {
                // The point of the Period is the bound of the interval that the quantity does not move.
                var interval = @in.operand[1].Should().BeOfType<Interval>().Subject;
                ShouldTakeThePointOfTheConvertedPeriod(start ? interval.high : interval.low, start);
            }
            EvaluatePeriodTiming(toolkit, library).Should().Be(expected);
        }

        [TestMethod]
        public void A_Fhir_Period_Included_In_A_List_Is_An_Element_Of_It()
        {
            // A list holds Periods, so the Period is not converted to an interval: In(E.period, { E.period }).
            var (toolkit, library, result) = TranslatePeriodTiming($"define Result: {MarchToMay} included in {{ {MarchToMay} }}");

            result.Should().BeOfType<In>().Which.operand[0].Should().BeOfType<Instance>();
            EvaluatePeriodTiming(toolkit, library).Should().Be(true);
        }

        [TestMethod]
        public void Ends_During_Day_Of_A_Fhir_Period_In_A_Query_Translates()
        {
            var (_, _, result) = TranslatePeriodTiming("""
                parameter "Measurement Period" Interval<DateTime>

                context Patient

                define Result: [Encounter] E where E.period ends during day of "Measurement Period"
                """);

            var @in = result.Should().BeOfType<Query>().Which.where.Should().BeOfType<In>().Subject;
            @in.precision.Should().Be(DateTimePrecision.Day);
            ShouldTakeThePointOfTheConvertedPeriod(@in.operand[0], start: false);
            @in.operand[1].Should().BeOfType<ParameterRef>();
        }

        [DataTestMethod]
        [DataRow("starts during", true)]
        [DataRow("ends during", false)]
        public void Starts_Or_Ends_During_Takes_The_Point_Of_A_DateTime_Interval(string phrase, bool starts)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(
                $"Interval[@2020-03-01T00:00:00.000Z, @2020-05-01T00:00:00.000Z] {phrase} Interval[@2020-01-01T00:00:00.000Z, @2020-04-01T00:00:00.000Z]");
            var @in = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            var point = @in.operand[0];
            (starts ? point.Should().BeOfType<Start>().Which.operand : point.Should().BeOfType<End>().Which.operand)
                .Should().BeOfType<Elm.Interval>();
            point.Should().HaveType(SystemTypes.DateTimeType);
            Run<bool?>(@in, library).Should().Be(starts);
        }

        [TestMethod]
        public void Starts_During_A_Value_Without_A_Start_Reports_Start()
        {
            CreateCqlToolkit().MakeLibraryFromExpression(
                "5 starts during Interval[1, 10]",
                ["Could not resolve call to operator Start with signature (Integer)*"]);
        }

        [DataTestMethod]
        [DataRow("includes start", true)]
        [DataRow("includes end", false)]
        public void Includes_Start_Or_End_Converts_A_Fhir_Period(string phrase, bool start)
        {
            var (toolkit, library, result) = TranslatePeriodTiming($"define Result: Interval[@2020-01-01T00:00:00.000Z, @2020-04-01T00:00:00.000Z] {phrase} {MarchToMay}");

            var operand = ((BinaryExpression)result).operand[1];
            ShouldTakeThePointOfTheConvertedPeriod(operand, start);
            EvaluatePeriodTiming(toolkit, library).Should().Be(start);
        }

        [DataTestMethod]
        [DataRow("starts same day as start", true)]
        [DataRow("ends same day as start", false)]
        public void Same_As_Converts_A_Fhir_Period(string phrase, bool starts)
        {
            var (toolkit, library, result) = TranslatePeriodTiming($"define Result: {MarchToMay} {phrase} Interval[@2020-03-01T00:00:00.000Z, @2020-04-01T00:00:00.000Z]");

            var sameAs = result.Should().BeOfType<SameAs>().Subject;
            ShouldTakeThePointOfTheConvertedPeriod(sameAs.operand[0], starts);
            sameAs.operand[1].Should().BeOfType<Start>();
            EvaluatePeriodTiming(toolkit, library).Should().Be(starts);
        }

        #endregion
    }
}
