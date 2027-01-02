/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Test
{
    [TestClass]
    public class QueryTest : Base
    {
        [TestMethod]
        public void String_lengths()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("from ({'hello', 'world'}) str return Length(str)");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.IntegerType.ToListType());
        }


        [TestMethod]
        public void Sort_asc()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("({4, 5, 1, 6, 2, 1}) sL sort asc");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.IntegerType.ToListType());

        }

        [TestMethod]
        public void Scalar_source()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("from (true) t return t and false");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.BooleanType);
            query.@return.Should().HaveType(SystemTypes.BooleanType);
        }
        [TestMethod]
        public void Vector_source()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("from ({ true, false }) t return t and false");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.BooleanType.ToListType());
            query.@return.Should().HaveType(SystemTypes.BooleanType.ToListType());
        }
        [TestMethod]
        public void Return_defaults_to_distinct()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("({ 1, 1, 2, 2, 3 }) N return N");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.@return.distinct.Should().BeTrue();
            Run<IEnumerable<int?>>(query, lib).Should().Equal(1, 2, 3);
        }

        [TestMethod]
        public void Return_distinct_removes_duplicates()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("({ 1, 1, 2, 2, 3 }) N return distinct N");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.@return.distinct.Should().BeTrue();
            Run<IEnumerable<int?>>(query, lib).Should().Equal(1, 2, 3);
        }

        [TestMethod]
        public void Return_all_keeps_duplicates()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("({ 1, 1, 2, 2, 3 }) N return all N");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.@return.distinct.Should().BeFalse();
            Run<IEnumerable<int?>>(query, lib).Should().Equal(1, 1, 2, 2, 3);
        }

        [TestMethod]
        public void Relationship_withscalarsources()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("""
                from(true) t
                with(false) f
                such that t != f
                where t
                return t
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
        }
        [TestMethod]
        public void Relationship_withbadidentifier()
        {
            CreateCqlToolkit().MakeLibrary($"""
                library Test version '1.0.0'

                define f: from (true) t
                    with(false) fl
                    such that t != x
                    where t is true
                    return t
                """, "Could not resolve identifier x in the current library.");
        }

        [TestMethod]
        public void Multiscalarsource()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("""
                from
                    (1) Num1,
                    (2) Num2
                    return Num1 + Num2
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.IntegerType);
            query.source.Should().HaveCount(2);
            query.source[0].Should().HaveType(SystemTypes.IntegerType);
            query.source[1].Should().HaveType(SystemTypes.IntegerType);
            query.@return.Should().HaveType(SystemTypes.IntegerType);
        }

        [TestMethod]
        public void Multivectorsource()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("""
                from
                    ( { 1, 2 } ) Num1,
                    ( { 3, 4 } ) Num2
                    return Num1 + Num2
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.IntegerType.ToListType());
            query.source.Should().HaveCount(2);
            query.source[0].Should().HaveType(SystemTypes.IntegerType.ToListType());
            query.source[1].Should().HaveType(SystemTypes.IntegerType.ToListType());
            query.@return.Should().HaveType(SystemTypes.IntegerType.ToListType());
        }

        [TestMethod]
        public void Multisource_without_return_infers_list_of_tuple_type()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("""
                from ({2, 3}) A, ({5, 6}) B
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            var listType = query.resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>().Subject;
            var tupleType = listType.elementType.Should().BeOfType<TupleTypeSpecifier>().Subject;
            tupleType.element.Should().HaveCount(2);
            tupleType.element[0].name.Should().Be("A");
            tupleType.element[0].elementType.Should().Be(SystemTypes.IntegerType);
            tupleType.element[1].name.Should().Be("B");
            tupleType.element[1].elementType.Should().Be(SystemTypes.IntegerType);
        }

        [TestMethod]
        public void Multisource_duplicate_alias_reports_translation_error()
        {
            CreateCqlToolkit().MakeLibrary("""
                library Test version '1.0.0'

                define q:
                  from ({2, 3}) A, ({5, 6}) A
                """, "Identifier A is already in use in this scope.");
        }

        [TestMethod]
        public void SortCallsFunction()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library SortCallsFluent version '1.0.0'

                define function foo(): 1

                define q: ({4, 5, 1, 6, 2, 1}) sL sort by foo() asc
                """);

            lib.GetErrors().Should().BeEmpty();
            lib.statements.Should().HaveCount(2);
            var expressions = lib.statements
                .Where(s => s.name == "q")
                .ToArray();
            expressions.Should().HaveCount(1);
            var query = expressions[0].expression.Should().BeOfType<Query>().Subject;
            query.sort.Should().NotBeNull();
            var byExpression = query.sort.by.Should().BeOfType<ByExpression[]>().Subject;
            byExpression.Should().HaveCount(1);
            var funcRef = byExpression[0].expression.Should().BeOfType<FunctionRef>().Subject;
            funcRef.name.Should().Be("foo");
            funcRef.signature.Should().NotBeNull().And.HaveCount(0);
            query.Should().HaveType(SystemTypes.IntegerType.ToListType());
        }


        [TestMethod]
        public void SortCallsFluent()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library SortCallsFluent version '1.0.0'

                define fluent function foo(i Integer): i

                define q: ({4, 5, 1, 6, 2, 1}) sL sort by foo() asc
                """);

            lib.GetErrors().Should().BeEmpty();
            lib.statements.Should().HaveCount(2);
            var expressions = lib.statements
                .Where(s => s.name == "q")
                .ToArray();
            expressions.Should().HaveCount(1);
            var query = expressions[0].expression.Should().BeOfType<Query>().Subject;
            query.sort.Should().NotBeNull();
            var byExpression = query.sort.by.Should().BeOfType<ByExpression[]>().Subject;
            byExpression.Should().HaveCount(1);
            var funcRef = byExpression[0].expression.Should().BeOfType<FunctionRef>().Subject;
            funcRef.name.Should().Be("foo");
            funcRef.signature.Should().NotBeNull().And.HaveCount(1);
            funcRef.signature[0].Should().Be(SystemTypes.IntegerType);
            query.Should().HaveType(SystemTypes.IntegerType.ToListType());

        }


        [TestMethod]
        public void SortPrefersFluent()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library SortCallsFluent version '1.0.0'

                define fluent function foo(i Integer): i
                define function foo(): 1

                define q: ({4, 5, 1, 6, 2, 1}) sL sort by foo() asc
                """);

            lib.GetErrors().Should().BeEmpty();
            lib.statements.Should().HaveCount(3);
            var expressions = lib.statements
                .Where(s => s.name == "q")
                .ToArray();
            expressions.Should().HaveCount(1);
            var query = expressions[0].expression.Should().BeOfType<Query>().Subject;
            query.sort.Should().NotBeNull();
            var byExpression = query.sort.by.Should().BeOfType<ByExpression[]>().Subject;
            byExpression.Should().HaveCount(1);
            var funcRef = byExpression[0].expression.Should().BeOfType<FunctionRef>().Subject;
            funcRef.name.Should().Be("foo");
            funcRef.signature.Should().NotBeNull().And.HaveCount(1);
            funcRef.signature[0].Should().Be(SystemTypes.IntegerType);
            query.Should().HaveType(SystemTypes.IntegerType.ToListType());

        }

        [TestMethod]
        public void Let()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Let version '1.0.0'
                define q:
                  from
                    ( { 1, 2, 3 } ) i
                    let x: i + 1
                    where x > 0
                    return x
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.let.Should().NotBeNull();
            query.let.Should().HaveCount(1);
            query.@return.Should().NotBeNull();
            query.@return.expression.Should().BeOfType<QueryLetRef>();
        }
        [TestMethod]
        public void Let_Redefinition()
        {
            // TODO: make this optionally fail w/ config options
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Let version '1.0.0'
                define q:
                  from
                    ( { 1, 2, 3 } ) i
                    let x: i + 1, x: i + 2
                    where x > 0
                    return x
                """);
            //", "Identifier x is already in use in this scope.");
        }
        [TestMethod]
        public void LetRedefineOperand()
        {
            // TODO: make this optionally fail w/ config options

            var lib = CreateCqlToolkit().MakeLibrary("""
                library Let version '1.0.0'
                define function q(x Integer):
                  from
                    ( { 1, 2, 3 } ) i
                    let x: i + 1
                    where x > 0
                    return x
                """);
            //", "Identifier x is already in use in this scope.");
        }

        [TestMethod]
        public void Relationship_withoutscalarsources()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression("""
                from(true) t
                without(false) f
                such that t != f
                where t
                return t
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.relationship.Should().HaveCount(1);
            query.relationship[0].Should().BeOfType<Without>();
        }

        [TestMethod]
        public void Relationship_withoutbadidentifier()
        {
            CreateCqlToolkit().MakeLibrary($"""
                library Test version '1.0.0'

                define f: from (true) t
                    without(false) fl
                    such that t != x
                    where t is true
                    return t
                """, "Could not resolve identifier x in the current library.");
        }

        [TestMethod]
        public void Claims_Query()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Claims version '1.0.0'

                using FHIR version '4.0.1'

                define q:
                    from [Claim] singleClaim
                        with singleClaim.careTeam careTeam
                        such that careTeam.provider is FHIR.Reference
                        and (careTeam.provider as FHIR.Reference).reference is null
                """);
            var q = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            var with = q.relationship[0].Should().BeOfType<With>().Subject;
            var property = with.expression.Should().BeOfType<Property>().Subject;
        }

        [TestMethod]
        public void SuchThat_WithAnyTypedElseBranch_TypesAsBoolean()
        {
            // Regression test for #1601: a such that clause built as `if <bool> then true else
            // <Any-typed>` (the Any typically coming from a call the translator could not resolve
            // to anything more specific) used to widen the whole conditional - and with it the
            // relationship clause's lambda - to Any, so Cql.Compiler's Where<T> binder had nothing
            // to bind against (`Func<T, object>` vs. the expected `Func<T, bool?>`). See
            // ElmFactory.If and ConditionalBranchTypeTest for the underlying fix.
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Claims version '1.0.0'

                using FHIR version '4.0.1'

                define function "Error"(message String): Message(null, true, 'E1', 'Error', message)

                define q:
                    from [Practitioner] p
                        with [PractitionerRole] r
                        such that if r.active then true else "Error"('not supported')
                """);
            var qDef = lib.ShouldDefine<ExpressionDef>("q");
            var q = qDef.expression.Should().BeOfType<Query>().Subject;
            var with = q.relationship[0].Should().BeOfType<With>().Subject;
            with.suchThat.Should().HaveType(SystemTypes.BooleanType);
        }

        [TestMethod]
        public void Return_Query()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Claims version '1.0.0'

                using FHIR version '4.0.1'

                define q:
                    [ExplanationOfBenefit] eob return eob.careTeam singleClaimCareTeam where true
                """);
            var q = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            q.resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>();
            ((ListTypeSpecifier)q.resultTypeSpecifier).elementType.Should().BeOfType<ListTypeSpecifier>();
        }

        [TestMethod]
        public void Where_Query()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Where version '1.0.0'

                using FHIR version '4.0.1'

                define q:
                    [Observation] o where o.status = 'final'
                """);
            var q = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            q.where.Should().NotBeNull();
            q.@return.Should().BeNull();
        }

        [TestMethod]
        public void WhereAndReturn_Query()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                 library Where version '1.0.0'

                 using FHIR version '4.0.1'

                 define q:
                     [Observation] o where o.status = 'final' return o.value
                 """);
            var q = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            q.where.Should().NotBeNull();
            q.@return.Should().NotBeNull();
        }

        [TestMethod]
        public void WhereAndCountAggregate_Query()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                 library Where version '1.0.0'

                 using FHIR version '4.0.1'

                 define q:
                     Count([Observation] o where o.status = 'final')
                 """);
            var c = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Count>();
            var q = c.source as Query;
            q.Should().NotBeNull();
            q.where.Should().NotBeNull();
            q.@return.Should().BeNull();
        }

        [TestMethod]
        public void Aggregate_Factorial()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Claims version '1.0.0'

                using FHIR version '4.0.1'

                define FactorialOfFive:
                  ({ 1, 2, 3, 4, 5 }) Num
                    aggregate Result starting 1: Result * Num
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.aggregate.identifier.Should().Be("Result");
            query.aggregate.expression.Should().NotBeNull();
            query.aggregate.expression.Should().BeOfType<Multiply>();
            query.aggregate.Should().NotBeNull();
            query.aggregate.Should().HaveType(SystemTypes.IntegerType);
            query.Should().HaveType(SystemTypes.IntegerType);
            var result = Run<int>(query, lib);
            result.Should().Be(120);

        }

        [TestMethod]
        [DataRow("sort asc", "1, 2, 3")]
        [DataRow("sort desc", "3, 2, 1")]
        [DataRow("sort by $this desc", "3, 2, 1")]
        public void Aggregate_ListResult_IsSorted(string sort, string expected)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                $"({{ 3, 1, 2 }}) Num aggregate Result starting (null as List<Integer>): Result union {{ Num }} {sort}");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            var result = Run<IEnumerable<int?>>(query, lib);
            string.Join(", ", result!).Should().Be(expected);
        }

        [TestMethod]
        public void Aggregate_ListResult_SortAppliesToTheResultNotTheSource()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                "({ 3, 1, 2 }) Num aggregate Result starting (null as List<Integer>): Result union { -Num } sort desc");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            var result = Run<IEnumerable<int?>>(query, lib);
            string.Join(", ", result!).Should().Be("-1, -2, -3");
        }

        [TestMethod]
        [DataRow("sort asc")]
        [DataRow("sort desc")]
        [DataRow("sort by $this")]
        public void Aggregate_NonListResult_CannotBeSorted(string sort) =>
            CreateCqlToolkit().MakeLibraryFromExpression(
                $"({{ 3, 1, 2 }}) Num aggregate Result starting 0: Result + Num {sort}",
                ["The sort clause cannot follow this aggregate clause: the aggregate's result is of type '*Integer*', and only a list can be sorted."]);

        [TestMethod]
        [DataRow("(5) X sort asc", "5")]
        [DataRow("(5) X sort desc", "5")]
        [DataRow("(5) X sort by $this", "5")]
        [DataRow("(5) X where X > 1 sort asc", "5")]
        [DataRow("(5) X where X > 9 sort asc", null)]
        [DataRow("(5) X return X + 1 sort desc", "6")]
        [DataRow("('a') X sort asc", "a")]
        [DataRow("(Interval[1, 3]) X sort desc", "[1, 3]")]
        [DataRow("(null as Integer) X sort asc", null)]
        public void SingleValueSource_Sorted_GivesThatValue(string expression, string? expected)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            var result = Run<object>(query, lib);
            result?.ToString().Should().Be(expected);
            (result is null).Should().Be(expected is null);
        }

        [TestMethod]
        [DataRow("({ 4, 5, 1, 6, 2, 1 }) X sort asc", "1, 1, 2, 4, 5, 6")]
        [DataRow("({ 4, 5, 1, 6, 2, 1 }) X sort desc", "6, 5, 4, 2, 1, 1")]
        [DataRow("({ 'b', 'c', 'a' }) X sort asc", "a, b, c")]
        public void ListSource_SortedByDirection(string expression, string expected)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            var result = Run<System.Collections.IEnumerable>(query, lib);
            string.Join(", ", result!.Cast<object>()).Should().Be(expected);
        }

        [TestMethod]
        public void AggregateFactorialDistinct()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Claims version '1.0.0'

                using FHIR version '4.0.1'

                define FactorialOfFive:
                  ({ 1, 2, 2, 3, 3, 4, 4, 5, 5 }) Num
                    aggregate distinct Result starting 1: Result * Num
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.aggregate.identifier.Should().Be("Result");
            query.aggregate.expression.Should().NotBeNull();
            query.aggregate.expression.Should().BeOfType<Multiply>();
            query.aggregate.Should().NotBeNull();
            query.aggregate.Should().HaveType(SystemTypes.IntegerType);
            query.Should().HaveType(SystemTypes.IntegerType);
            var result = Run<int?>(query, lib);
            result.Should().Be(120);
        }

        [TestMethod]
        public void AggregateDistinct_MultiSourceQuery_AggregatesEachDistinctTupleOnce()
        {
            // The cross join yields 8 tuples, of which only { X: 1, Y: 1 } and { X: 2, Y: 1 } are distinct.
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                "from ({1, 2, 2, 1}) X, ({1, 1}) Y aggregate distinct Agg starting 0: Agg + X + Y");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.source.Should().HaveCount(2);
            query.aggregate.distinct.Should().BeTrue();
            query.Should().HaveType(SystemTypes.IntegerType);
            Run<int?>(query, lib).Should().Be((1 + 1) + (2 + 1));
        }

        [TestMethod]
        public void Aggregate_MultiSourceQuery_WithoutDistinct_AggregatesEveryTuple()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                "from ({1, 2, 2, 1}) X, ({1, 1}) Y aggregate Agg starting 0: Agg + X + Y");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.aggregate.distinct.Should().BeFalse();
            Run<int?>(query, lib).Should().Be(2 * (1 + 2 + 2 + 1) + 4 * (1 + 1));
        }

        [TestMethod]
        public void AggregateDistinct_MultiSourceQueryOfMixedTypes_CountsDistinctTuples()
        {
            // Tuples { S: 'a', N: 1 } and { S: 'b', N: 1 } each occur several times in the cross join.
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                "from ({'a', 'b', 'a'}) S, ({1, 1}) N aggregate distinct Count starting 0: Count + 1");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.source.Should().HaveCount(2);
            query.Should().HaveType(SystemTypes.IntegerType);
            Run<int?>(query, lib).Should().Be(2);
        }

        [TestMethod]
        public void AggregateDistinct_ResultTypeDiffersFromElementType_CountsDistinctItems()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                "({'a', 'b', 'a', 'c', 'b'}) S aggregate distinct Count starting 0: Count + 1");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.aggregate.distinct.Should().BeTrue();
            query.Should().HaveType(SystemTypes.IntegerType);
            Run<int?>(query, lib).Should().Be(3);
        }

        [TestMethod]
        public void AggregateDistinct_DecimalResultOverIntegerItems_SumsDistinctItems()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                "({1, 1, 2, 3, 3}) N aggregate distinct R starting 0.5: R + N");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.DecimalType);
            Run<decimal?>(query, lib).Should().Be(6.5m);
        }

        [TestMethod]
        public void AggregateDistinct_ListAccumulator_RemovesDuplicateItemsBeforeAggregating()
        {
            // Each item is appended twice. Distinct items before aggregation give { 1, 1, 2, 2 };
            // a distinct over the aggregated result would instead give { 1, 2 }.
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                "({1, 2, 1}) N aggregate distinct R starting (List<Integer>{}): Flatten({ R, { N, N } })");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.IntegerType.ToListType());
            Run<IEnumerable<int?>>(query, lib).Should().Equal(1, 1, 2, 2);
        }

        [TestMethod]
        public void Aggregate_ListAccumulator_WithoutDistinct_AggregatesEveryItem()
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                "({1, 2, 1}) N aggregate R starting (List<Integer>{}): Flatten({ R, { N, N } })");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            Run<IEnumerable<int?>>(query, lib).Should().Equal(1, 1, 2, 2, 1, 1);
        }

        [TestMethod]
        public void Aggregate_FactorialNoStarting()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Claims version '1.0.0'

                using FHIR version '4.0.1'

                define FactorialOfFive:
                  ({ 1, 2, 3, 4, 5 }) Num
                    aggregate Result: Result * Num
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.aggregate.identifier.Should().Be("Result");
            query.aggregate.expression.Should().NotBeNull();
            query.aggregate.expression.Should().BeOfType<Multiply>();
            query.aggregate.Should().NotBeNull();
            query.aggregate.Should().HaveType(SystemTypes.IntegerType);
            query.Should().HaveType(SystemTypes.IntegerType);
            var result = Run<int?>(query, lib);
            result.Should().BeNull();
        }

        [TestMethod]
        public void Aggregate_StartingQuantity()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Claims version '1.0.0'

                define TotalDose:
                  ({ 1 'mg', 2 'mg', 3 'mg' }) Dose
                    aggregate Total starting 10 'mg': Total + Dose
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            var starting = query.aggregate.starting.Should().BeOfType<Quantity>().Subject;
            starting.value.Should().Be(10m);
            starting.unit.Should().Be("mg");
            query.aggregate.starting.Should().HaveType(SystemTypes.QuantityType);
            query.aggregate.expression.Should().BeOfType<Add>();
            query.aggregate.Should().HaveType(SystemTypes.QuantityType);
            query.Should().HaveType(SystemTypes.QuantityType);
            var result = Run<Hl7.Cql.Primitives.CqlQuantity>(query, lib);
            result.Should().NotBeNull();
            result!.value.Should().Be(16m);
            result.unit.Should().Be("mg");
        }

        [TestMethod]
        public void AggregateListAccumulator()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library Claims version '1.0.0'

                using FHIR version '4.0.1'

                define fluent function "Collapse direct transfers"(intervals List<Interval<System.Date>>):
                    from (Skip(intervals,1)) interval
                        aggregate result starting ( {First(intervals)} as List<Interval<System.Date>> ):
                            if start of interval in Interval[ Last(result).high, Last(result).high + 1 day ]
                             then flatten({ (result) r where r !~ Last(result),
                                            { Interval[Last(result).low, interval.high] }
                                        })
                            else flatten({result, {interval}})
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            query.Should().HaveType(SystemTypes.DateType.ToIntervalType().ToListType());
        }

        [TestMethod]
        public void Multisource_sort_by_expression()
        {
            var lib = CreateCqlToolkit().MakeLibrary("""
                library MultisourceSort version '1.0.0'

                define "Multisource sort by expression":
                  from 
                    ({3, 1}) Num1,
                    ({4, 2}) Num2
                  return Tuple { sum: Num1 + Num2, n1: Num1, n2: Num2 }
                  sort by sum desc
                """);

            lib.GetErrors().Should().BeEmpty();
            lib.statements.Should().HaveCount(1);
            var expression = lib.statements[0].expression.Should().BeOfType<Query>().Subject;
            expression.source.Should().HaveCount(2);
            expression.sort.Should().NotBeNull();
            expression.sort.by.Should().HaveCount(1);
            var byExpression = expression.sort.by[0].Should().BeOfType<ByExpression>().Subject;
            byExpression.direction.Should().Be(SortDirection.desc);
        }

        private const string SortRows = """
            { Tuple { id: 1, a: 2, b: 1 },
              Tuple { id: 2, a: 1, b: 5 },
              Tuple { id: 3, a: 2, b: 3 },
              Tuple { id: 4, a: 1, b: 4 } }
            """;

        [TestMethod]
        [DataRow("sort by a, b desc", new[] { 2, 4, 3, 1 })]
        [DataRow("sort by a desc, b", new[] { 1, 3, 4, 2 })]
        [DataRow("sort by a, b", new[] { 4, 2, 1, 3 })]
        [DataRow("sort by b", new[] { 1, 3, 4, 2 })]
        public void Sort_by_two_columns_orders_ties_by_the_second(string sort, int[] expectedIds)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                $"(({SortRows}) T {sort}) S return S.id");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            var sorted = (Query)query.source[0].expression;
            // This translator emits ByExpression for a column name; other translators emit ByColumn,
            // as in published measure ELM. Rewrite the items so the ByColumn path is compiled.
            sorted.sort.by = sorted.sort.by
                .Select(by =>
                {
                    var property = by.Should().BeOfType<ByExpression>().Subject
                        .expression.Should().BeOfType<Property>().Subject;
                    return (SortByItem)new ByColumn
                    {
                        path = property.path,
                        direction = by.direction,
                        resultTypeName = property.resultTypeName,
                        resultTypeSpecifier = property.resultTypeSpecifier,
                    };
                })
                .ToArray();
            Run<IEnumerable<int?>>(query, lib).Should().Equal(expectedIds.Cast<int?>());
        }

        [TestMethod]
        [DataRow("sort by Abs(a), Abs(b) desc", new[] { 2, 4, 3, 1 })]
        [DataRow("sort by Abs(a) desc, Abs(b)", new[] { 1, 3, 4, 2 })]
        public void Sort_by_two_expressions_orders_ties_by_the_second(string sort, int[] expectedIds)
        {
            var lib = CreateCqlToolkit().MakeLibraryFromExpression(
                $"(({SortRows}) T {sort}) S return S.id");
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            ((Query)query.source[0].expression).sort.by.Should().AllBeOfType<ByExpression>();
            Run<IEnumerable<int?>>(query, lib).Should().Equal(expectedIds.Cast<int?>());
        }

        [TestMethod]
        [DataRow("sort by a, b", new[] { 2, 4, 3, 1 })]
        [DataRow("sort by a, b desc", new[] { 4, 2, 1, 3 })]
        public void Sort_by_two_columns_places_nulls_in_the_second_key(string sort, int[] expectedIds)
        {
            // Null sorts first ascending and last descending, within the ties of the first key.
            var lib = CreateCqlToolkit().MakeLibraryFromExpression($$"""
                (({ Tuple { id: 1, a: 2, b: 7 },
                    Tuple { id: 2, a: 1, b: null as Integer },
                    Tuple { id: 3, a: 2, b: null as Integer },
                    Tuple { id: 4, a: 1, b: 4 } }) T {{sort}}) S return S.id
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            Run<IEnumerable<int?>>(query, lib).Should().Equal(expectedIds.Cast<int?>());
        }

        [TestMethod]
        [DataRow("sort by a, b, c", new[] { 3, 6, 1, 4, 5, 2 })]
        [DataRow("sort by a desc, b, c desc", new[] { 2, 5, 6, 3, 4, 1 })]
        [DataRow("sort by a, b desc, c", new[] { 1, 4, 3, 6, 5, 2 })]
        public void Sort_by_three_columns_orders_ties_by_each_next_item(string sort, int[] expectedIds)
        {
            // Every pair of rows that ties on a and b is ordered by c alone.
            var lib = CreateCqlToolkit().MakeLibraryFromExpression($$"""
                (({ Tuple { id: 1, a: 1, b: 2, c: 1 },
                    Tuple { id: 2, a: 2, b: 1, c: 2 },
                    Tuple { id: 3, a: 1, b: 1, c: 1 },
                    Tuple { id: 4, a: 1, b: 2, c: 2 },
                    Tuple { id: 5, a: 2, b: 1, c: 1 },
                    Tuple { id: 6, a: 1, b: 1, c: 2 } }) T {{sort}}) S return S.id
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            ((Query)query.source[0].expression).sort.by.Should().HaveCount(3);
            Run<IEnumerable<int?>>(query, lib).Should().Equal(expectedIds.Cast<int?>());
        }

        [TestMethod]
        [DataRow("sort by a, b", new[] { 4, 2, 3, 1 })]
        [DataRow("sort by a desc, b", new[] { 1, 3, 4, 2 })]
        [DataRow("sort by a desc, b desc", new[] { 1, 3, 2, 4 })]
        public void Sort_by_two_columns_orders_nulls_in_the_first_key_by_the_second(string sort, int[] expectedIds)
        {
            // Null sorts first ascending and last descending; the rows whose first key is null tie on it.
            var lib = CreateCqlToolkit().MakeLibraryFromExpression($$"""
                (({ Tuple { id: 1, a: 2, b: 1 },
                    Tuple { id: 2, a: null as Integer, b: 5 },
                    Tuple { id: 3, a: 1, b: 3 },
                    Tuple { id: 4, a: null as Integer, b: 4 } }) T {{sort}}) S return S.id
                """);
            var query = lib.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Query>();
            Run<IEnumerable<int?>>(query, lib).Should().Equal(expectedIds.Cast<int?>());
        }

        [TestMethod]
        public void UnresolvedQuerySourceIsReported()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library UnresolvedQuerySource version '1.0.0'

                define private Query: NoSuchDefine E return E
                """, "Could not resolve identifier NoSuchDefine in the current library.");

            library.ShouldDefine<ExpressionDef>("Query")
                   .expression!.resultTypeSpecifier.Should().BeOfType<ListTypeSpecifier>();
        }
    }
}
