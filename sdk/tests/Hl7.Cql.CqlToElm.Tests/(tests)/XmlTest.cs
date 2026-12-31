/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Comparers;
using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;
using Hl7.Cql.Runtime;

namespace Hl7.Cql.CqlToElm.Test
{
    using Expression = Hl7.Cql.Elm.Expression;

    [TestClass]
    public class XmlTest : Base
    {
        static XmlTest()
        {
            CqlContext = FhirCqlContext.CreateContext(
                now: NowValue,
                configureComparers: cqlComparers => cqlComparers.Register(typeof(TupleBaseType), new LegacyTupleBaseTypeComparer(cqlComparers)));
        }

        private static readonly XmlSerializer Serializer = new(typeof(Xml.Tests));
        private static readonly DateTimeOffset NowValue = new(2020, 1, 2, 3, 4, 0, TimeSpan.Zero);
        private static readonly CqlContext CqlContext;

        private static void WriteLineToFile(string path, string line)
        {
            //File.AppendAllLines(path, [line]);
        }


        [DynamicData(nameof(GetTests), DynamicDataSourceType.Method, DynamicDataDisplayName = nameof(DisplayName), UnfoldingStrategy = TestDataSourceUnfoldingStrategy.Unfold)]
        [TestMethod]
        public void Run(TestCase testCase)
        {
            string testFullName = $"{testCase.Category}: {testCase.TestName}";

            if (SkippedTests.DoesNotCompile.TryGetValue(testCase.TestName, out var reason))
                Assert.Inconclusive($"Case {testFullName} skipped: {reason}");

            var cqlToolkit = CreateCqlToolkit();
            var expression = cqlToolkit.Expression(testCase.Expression);
            // A warning does not keep the expression from compiling.
            var expressionErrors = expression.GetErrors().Where(e => e.errorSeverity == ErrorSeverity.error).ToArray();
            if (expressionErrors.Any())
            {
                var joinedExpressionMessages = string.Join("; ", expressionErrors.Select(e=>e.message));
                WriteLineToFile(
                    """c:\temp\XmlTest.does-not-compile.txt""",
                    $$"""{ "{{testCase.TestName}}", "{{joinedExpressionMessages}}" },"""
                );
                Assert.Fail($"Case {testFullName} expression compiled with errors: {joinedExpressionMessages}");
                return;
            }

            if (testCase.Expectation is null)
            {
                WriteLineToFile(
                    """c:\temp\XmlTest.missing-expectation.txt""",
                    $$"""{ "{{testCase.TestName}}", "Missing expectation" },"""
                );
                Assert.Inconclusive($"Case {testFullName} is inconclusive; no expectation provided");
                return;
            }

            var expectation = cqlToolkit.Expression(testCase.Expectation);
            var expectationErrors = expectation.GetErrors().Where(e => e.errorSeverity == ErrorSeverity.error).ToArray();
            if (expectationErrors.Any())
            {
                var joinedMessages = string.Join("; ", expectationErrors.Select(e=>e.message));
                WriteLineToFile(
                    """c:\temp\XmlTest.expectation-did-not-compile.txt""",
                    $$"""{ "{{testCase.TestName}}", "{{joinedMessages}}" },"""
                );
                Assert.Fail($"Case {testFullName} expectation compiled with errors: {joinedMessages}");
                return;
            }

            if (SkippedTests.DoesNotMatchExpectation.TryGetValue(testCase.TestName, out var doesNotMatchReason))
            {
                WriteLineToFile(
                    """c:\temp\XmlTest.expectation-did-not-match.txt""",
                    $$"""{ "{{testCase.TestName}}", "{{doesNotMatchReason}}" },"""
                );
                Assert.Inconclusive($"Cannot evaluate case {testFullName}: {testCase.TestName}: {doesNotMatchReason}");
                return;
            }

            // The suite writes an uncertain result as the Interval of its possible values. An uncertainty is not a CQL
            // Interval, so its bounds are compared.
            if (expression.resultTypeSpecifier == SystemTypes.IntegerType && expectation is Elm.Interval)
            {
                var uncertainty = Run(expression, CreateTempLibrary(), CqlContext);
                var expectedRange = (CqlInterval<int?>)Run(expectation, CreateTempLibrary(), CqlContext)!;
                Assert.AreEqual(
                    new CqlUncertain<int>(expectedRange.low!.Value, expectedRange.high!.Value),
                    uncertainty,
                    $"Case {testFullName} assertion failed.");
                return;
            }

            Expression equal = Equals(expression, expectation);
            // Runs through the real ELM -> IR -> C# -> assembly pipeline (Base.Run), same as
            // every other test in this suite, so evaluation happens via the AssemblyCompiler.
            var equalResult = (bool?)Run(equal, CreateTempLibrary(), CqlContext);
            if (equalResult != true)
            {
                var expressionValue = Run(expression, CreateTempLibrary(), CqlContext);
                var expectationValue = Run(expectation, CreateTempLibrary(), CqlContext);
                WriteLineToFile(
                    """c:\temp\XmlTest.assertion-failed.txt""",
                    $$"""{ "{{testCase.TestName}}", "actual: {{expressionValue}} does not meet expectation: {{expectationValue}}"""
                );
                Assert.Fail($"Case {testFullName} assertion failed. Expected '{expectationValue}', but got '{expressionValue}'");
            }
        }

        private static Expression Equals(Expression expression, Expression expectation)
        {
            var fluentCqlToolkit = CreateCqlToolkit();
            var invocationBuilder = fluentCqlToolkit.GetInvocationBuilder();
            var elmFactory = fluentCqlToolkit.GetElmFactory();
            var equal = invocationBuilder.Invoke(SystemLibrary.Equal, expression, expectation);
            var @if = new If
            {
                condition = new And
                {
                    operand = new[]
                    {
                        new IsNull { operand = expression }.WithResultType(SystemTypes.BooleanType),
                        new IsNull { operand = expectation }.WithResultType(SystemTypes.BooleanType),
                    }
                }.WithResultType(SystemTypes.BooleanType),
                then = elmFactory.Literal(true),
                @else = equal,
            }.WithResultType(SystemTypes.BooleanType);
            return @if;
        }

        public static string DisplayName(MethodInfo method, object[] data)
        {
            var tc = (TestCase)data[0];
            return $"{tc.File}: {tc.Category}/{tc.TestName}";
        }

        // The specification version this SDK implements. A test whose feature was introduced in a later version
        // (`version`), or last appears in an earlier one (`versionTo`), does not apply.
        private static readonly Version TargetVersion = new(1, 5, 3);

        private static bool AppliesToTargetVersion(string? version, string? versionTo) =>
            (version is null || ParseVersion(version) <= TargetVersion)
            && (versionTo is null || ParseVersion(versionTo) >= TargetVersion);

        private static Version ParseVersion(string version) =>
            Version.Parse(version.Contains('.') ? version : version + ".0");

        public static IEnumerable<object[]> GetTests()
        {
            var dir = new DirectoryInfo(Path.Combine("Input", "DQIC"));
            foreach (var xml in dir.GetFiles("*.xml"))
            {
                using var file = xml.OpenRead();
                var tests = (Xml.Tests)Serializer.Deserialize(file)!;
                foreach (var group in tests.group ?? [])
                {
                    foreach (var test in group.test ?? [])
                    {
                        // A test that provides a library instead of an expression, or expects an error, is not run.
                        if (test.expression is not { invalidSpecified: false } expression)
                            continue;
                        if (!AppliesToTargetVersion(test.version ?? group.version ?? tests.version, test.versionTo ?? group.versionTo ?? tests.versionTo))
                            continue;

                        yield return new object[] { new TestCase(xml.Name, group.name!, test.name!, expression.Value!, test.output?.Single().Value) };
                    }
                }
            }
        }

        [TestMethod]
        public void GetTests_SelectsTheCasesThatApplyToTheTargetVersion()
        {
            var names = GetTests().Select(data => ((TestCase)data[0]).TestName).ToHashSet();

            // Introduced in a later version (version="2.0").
            Assert.IsFalse(names.Contains("SliceAll"));
            // Last appears in an earlier version (versionTo="1.3").
            Assert.IsFalse(names.Contains("DateTimeComponentFromTimezoneOffset"));
            // Last appears in the target version itself (versionTo="1.5.3").
            Assert.IsTrue(names.Contains("PredecessorOf1D"));
            // Inherits its version from the group and file (version="1.0").
            Assert.IsTrue(names.Contains("HighBoundaryNull"));
        }

        [Serializable]
        public record TestCase(string File, string Category, string TestName, string Expression, string? Expectation);
    }

    /// <summary>
    /// Legacy tuple comparer, only needed when invoking definitions directly.
    /// When generating C#, different value tuples are generated.
    /// At runtime, <see cref="CqlComparers"/> uses its nested CqlTupleTypeComparer
    /// (in Hl7.Cql.Runtime/Comparers/CqlComparers.CqlTupleTypeComparer.cs) for ITuple-based tuples.
    /// </summary>
    file class LegacyTupleBaseTypeComparer(CqlComparers memberComparer) :
        CqlComparer<TupleBaseType?>(
            CqlComparerEqualsImplementation.Compare,
            CqlComparerEquivalentImplementation.Compare)
    {

        protected override int? CompareValues(
            TupleBaseType x,
            TupleBaseType y,
            string? precision)
        {
            var xType = x.GetType();
            var yType = y.GetType();
            if (xType != yType)
                return null;

            var joined = from xProp in xType.GetProperties()
                         join yProp in yType.GetProperties() on xProp equals yProp into g
                         from foundY in g.DefaultIfEmpty()
                         select new
                         {
                             Property = xProp,
                             XValue = xProp.GetValue(x),
                             YValue = foundY == null ? null : foundY.GetValue(y)
                         };

            // NOTE: This null-handling logic mirrors CqlTupleTypeComparer.CompareValues
            // in Hl7.Cql.Runtime/Comparers/CqlComparers.CqlTupleTypeComparer.cs.
            bool hasNull = false;
            foreach (var prop in joined)
            {
                if (prop.XValue is null || prop.YValue is null)
                {
                    if (prop.XValue is not null || prop.YValue is not null)
                        hasNull = true; // one null, one non-null → unknown
                    continue;           // both null → equal for this element
                }

                var compare = memberComparer.CompareMembers(prop.XValue, prop.YValue, precision);
                if (compare is null)
                    hasNull = true;
                else if (compare is not 0)
                    return compare;
            }

            return hasNull ? null : 0;
        }
    }
}
