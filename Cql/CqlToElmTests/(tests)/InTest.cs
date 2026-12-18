/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.Json;
using System.Text.Json.Nodes;
using Hl7.Cql.Elm;
using Hl7.Cql.Elm.Serialization;
using ElmExpression = Hl7.Cql.Elm.Expression;

namespace Hl7.Cql.CqlToElm.Test
{
    [TestClass]
    public class InTest : Base
    {
         [TestMethod]
        public void Starts_Properly_Within_Start()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library InTest version '1.0.0'

                define private Starts_Properly_Within_Start: Interval[@2023, @2030] starts properly within 1 year of start Interval[@2022, @2030]
                """);
            Assert.IsNotNull(library.statements);
            Assert.AreEqual(1, library.statements.Length);
            Assert.IsNotNull(library.statements[0].expression.localId);
            Assert.IsNotNull(library.statements[0].expression.locator);
            Assert.IsInstanceOfType(library.statements[0].expression, typeof(In));
            {
                var includedIn = (In)library.statements[0].expression;
                Assert.IsFalse(includedIn.precisionSpecified);
                Assert.AreEqual($"{{{SystemUri}}}Boolean", includedIn.resultTypeName.Name);
                Assert.IsInstanceOfType(includedIn.resultTypeSpecifier, typeof(NamedTypeSpecifier));
                Assert.AreEqual($"{{{SystemUri}}}Boolean", ((NamedTypeSpecifier)includedIn.resultTypeSpecifier).name.Name);
                Assert.IsNotNull(includedIn.operand);
                Assert.AreEqual(2, includedIn.operand.Length);
                Assert.IsInstanceOfType(includedIn.operand[0], typeof(Start));
                Assert.IsInstanceOfType(includedIn.operand[1], typeof(Interval));
                var result = Run(includedIn, library);
                Assert.IsInstanceOfType(result, typeof(bool?));
                Assert.AreEqual(false, result);
            }
        }

        [TestMethod]
        public void Starts_Within_Start()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library InTest version '1.0.0'

                define f: Interval[@2023, @2030] starts within 1 year of start Interval[@2022, @2030]
                """);
            library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
        }


        [TestMethod]
        public void Properly_Within_Start()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library InTest version '1.0.0'

                define private Properly_Within_Start: Interval[@2023, @2030] properly within 1 year of start Interval[@2022, @2030]
                """);
            var @in = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
        }

        [TestMethod]
        public void TestInNullBoundaries()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("5 in Interval[null as Integer, null as Integer]");
            var @in = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            var result = Run<bool?>(@in, lib);
            Assert.IsTrue(result);
        }

        [TestMethod]
        public void NullContains5()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("null contains 5");
            var contains = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Contains>();
            Assert.IsFalse(Run<bool?>(contains, lib));
        }

        [TestMethod]
        [DataRow("null contains 4", DisplayName = "null contains Integer")]
        [DataRow("null contains @2024-01-01", DisplayName = "null contains Date")]
        [DataRow("5 in null", DisplayName = "Integer in null")]
        [DataRow("@T10:00 in null", DisplayName = "Time in null")]
        public void UntypedNullCollection_ResolvesToListOverload(string expression)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var statement = lib.statements[0].expression;
            var (collection, element) = statement switch
            {
                Contains contains => (contains.operand[0], contains.operand[1]),
                In @in => (@in.operand[1], @in.operand[0]),
                _ => throw new AssertFailedException($"Expected Contains or In, got {statement.GetType().Name}."),
            };
            lib.GetErrors().Should().BeEmpty();
            var list = collection.resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>().Subject;
            Assert.AreEqual(element.resultTypeSpecifier, list.elementType);
            Assert.IsFalse(Run<bool?>(statement, lib));
        }

        [TestMethod]
        [DataRow("null contains 'a'", false)]
        [DataRow("(null as List<Integer>) contains 4", false)]
        [DataRow("(null as Interval<Integer>) contains 4", false)]
        [DataRow("5 in (null as Interval<Integer>)", false)]
        [DataRow("null in { 1, null }", true)]
        public void NullCollections_Unchanged(string expression, bool expected)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var statement = lib.statements[0].expression;
            lib.GetErrors().Should().BeEmpty();
            Assert.AreEqual(expected, Run<bool?>(statement, lib));
        }

        [TestMethod]
        public void Starts_Within_PointInterval()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library InTest version '1.0.0'

                define f:
                    Interval[@2024-07-23, @2024-07-30] starts within 1 day of end of Interval[@2024-07-17, @2024-07-24]
                """);
            // 'end of ...' is a point operand, so the closed form carries the "and B is not null" guard.
            library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>()
                .operand[0].Should().BeOfType<In>();
        }

        [TestMethod]
        [DataRow("@2024-01-05", "", "@2024-01-03", true, DisplayName = "point within point")]
        [DataRow("@2024-01-05", "properly ", "@2024-01-03", false, DisplayName = "point properly within point")]
        [DataRow("@2024-01-05", "", "Interval[@2024-01-01, @2024-01-03]", false, DisplayName = "point within interval")]
        [DataRow("@2024-01-05", "properly ", "Interval[@2024-01-01, @2024-01-03]", false, DisplayName = "point properly within interval")]
        [DataRow("@2024-01-05", "", "start Interval[@2024-01-01, @2024-01-03]", false, DisplayName = "point within start of interval")]
        [DataRow("@2024-01-05", "properly ", "end Interval[@2024-01-01, @2024-01-03]", false, DisplayName = "point properly within end of interval")]
        [DataRow("Interval[@2024-01-05, @2024-01-06]", "", "@2024-01-03", true, DisplayName = "interval within point")]
        [DataRow("Interval[@2024-01-05, @2024-01-06]", "properly ", "@2024-01-03", false, DisplayName = "interval properly within point")]
        [DataRow("Interval[@2024-01-05, @2024-01-06]", "", "Interval[@2024-01-01, @2024-01-03]", false, DisplayName = "interval within interval")]
        [DataRow("Interval[@2024-01-05, @2024-01-06]", "properly ", "Interval[@2024-01-01, @2024-01-03]", false, DisplayName = "interval properly within interval")]
        public void Occurs_Within_IsTranslatedAsWithin(string left, string properly, string right, bool guardedAgainstNullPoint)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library InTest version '1.0.0'

                define Occurs: {left} occurs {properly}within 3 days of {right}
                define Plain: {left} {properly}within 3 days of {right}
                """);
            library.GetErrors().Should().BeEmpty();

            var occurs = library.statements.Single(s => s.name == "Occurs").expression;
            var plain = library.statements.Single(s => s.name == "Plain").expression;

            // The spec defines a closed 'within' of a point B as "... in [B - Q, B + Q] and B is not null".
            if (guardedAgainstNullPoint)
            {
                var and = occurs.Should().BeOfType<And>().Subject;
                and.operand.Should().HaveCount(2);
                and.operand[0].Should().BeOfType<In>();
                var not = and.operand[1].Should().BeOfType<Not>().Subject;
                var isNull = not.operand.Should().BeOfType<IsNull>().Subject;
                // IsNull takes Any, so the point may arrive cast to it.
                var point = isNull.operand is As { operand: { } cast } ? cast : isNull.operand;
                point.Should().BeOfType<Date>();
            }
            else
                occurs.Should().BeOfType<In>();

            var occursJson = WithoutIdsAndLocators(occurs);
            var plainJson = WithoutIdsAndLocators(plain);
            JsonNode.DeepEquals(occursJson, plainJson).Should().BeTrue(
                $"'occurs' is ignored, so the ELM should be the same.{Environment.NewLine}occurs: {occursJson}{Environment.NewLine}plain: {plainJson}");
        }

        [TestMethod]
        [DataRow("@2024-01-05", "", "@2024-01-03", true, DisplayName = "inside the range")]
        [DataRow("@2023-12-31", "", "@2024-01-03", true, DisplayName = "on the lower boundary")]
        [DataRow("@2024-01-06", "", "@2024-01-03", true, DisplayName = "on the upper boundary")]
        [DataRow("@2024-01-06", "properly ", "@2024-01-03", false, DisplayName = "properly, on the upper boundary")]
        [DataRow("@2024-01-05", "properly ", "@2024-01-03", true, DisplayName = "properly, inside the range")]
        [DataRow("@2024-01-10", "", "@2024-01-03", false, DisplayName = "outside the range")]
        // Closed boundaries computed from a null point are null, which membership reads as unbounded,
        // so the membership is true and the "and B is not null" guard makes the whole phrase false.
        [DataRow("@2020-01-05", "", "(null as Date)", false, DisplayName = "of a null point")]
        // Open boundaries that are null are unknown, so the membership itself is null.
        [DataRow("@2020-01-05", "properly ", "(null as Date)", null, DisplayName = "properly, of a null point")]
        public void Occurs_Within_PointOfPoint_Evaluates(string left, string properly, string right, bool? expected)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library InTest version '1.0.0'

                define f: {left} occurs {properly}within 3 days of {right}
                """);
            ElmExpression expression = properly.Length == 0
                ? library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>()
                : library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            Run<bool?>(expression, library).Should().Be(expected);
        }

        private static JsonNode WithoutIdsAndLocators(ElmExpression expression)
        {
            var node = JsonSerializer.SerializeToNode<ElmExpression>(expression, LibraryJsonSerializer.BuildSerializerOptions())!;
            strip(node);
            return node;

            static void strip(JsonNode? node)
            {
                switch (node)
                {
                    case JsonObject obj:
                        obj.Remove("localId");
                        obj.Remove("locator");
                        foreach (var (_, child) in obj)
                            strip(child);
                        break;
                    case JsonArray array:
                        foreach (var child in array)
                            strip(child);
                        break;
                }
            }
        }

        // Integration test for the bug described in the issue: @2026-05-14 in c.onset
        // Bug 1: Date → DateTime coercion should use ToDateTime (not As)
        // Bug 2: Choice<..., Period, ...> → Interval<DateTime> should unwrap to Period and call FHIRHelpers.ToInterval
        [TestMethod]
        public void DateInFhirConditionOnset()
        {
            var library = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library Test
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'

                define test:
                    from [Condition] c
                    where @2026-05-14 in c.onset
                    return c.id
                """);

            // Before the fix, the CQL-to-ELM translator would produce incorrect As nodes
            // instead of ToDateTime and FHIRHelpers.ToInterval. This test verifies the fix.
            library.GetErrors().Should().BeEmpty();

            // Locate the In expression within the query's where clause
            var testStatement = library.statements.FirstOrDefault(s => s.name == "test");
            Assert.IsNotNull(testStatement, "Expected a 'test' statement in the library");
            var query = testStatement.expression as Query;
            Assert.IsNotNull(query, $"Expected a Query but got {testStatement.expression?.GetType().Name ?? "null"}");

            Assert.IsInstanceOfType(query.where, typeof(In));
            var inExpr = (In)query.where;
            Assert.IsNotNull(inExpr.operand, "Expected inExpr.operand to be non-null");
            Assert.AreEqual(2, inExpr.operand.Length, "Expected inExpr.operand to have 2 elements");

            // Left operand: ToDateTime(@2026-05-14) — Bug 1 fix
            Assert.IsInstanceOfType(inExpr.operand[0], typeof(ToDateTime),
                $"Expected ToDateTime but got {inExpr.operand[0]?.GetType().Name}");

            // Right operand: FHIRHelpers.ToInterval(c.onset as FHIR.Period) — Bug 2 fix
            Assert.IsInstanceOfType(inExpr.operand[1], typeof(FunctionRef),
                $"Expected FunctionRef but got {inExpr.operand[1]?.GetType().Name}");
            var fr = (FunctionRef)inExpr.operand[1];
            Assert.AreEqual("FHIRHelpers", fr.libraryName);
            Assert.AreEqual("ToInterval", fr.name);
            Assert.AreEqual(1, fr.operand?.Length);
            Assert.IsInstanceOfType(fr.operand![0], typeof(As));
        }
    }
}