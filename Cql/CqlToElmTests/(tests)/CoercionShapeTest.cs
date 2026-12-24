/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Text.RegularExpressions;
using Hl7.Cql.CodeGeneration.NET.Toolkit;
using Hl7.Cql.CqlToElm.Toolkit;
using Hl7.Cql.Elm;
using Hl7.Cql.Fhir;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.CqlToElm.Test
{
    /// <summary>
    /// The ELM written where an argument is converted to the type of its operand, in the shapes the reference
    /// translator writes: an interval selector converted to another point type converts each of its boundaries, and
    /// an argument of an operand declared <c>Any</c> is passed without a cast. An interval that is not a selector is
    /// the exception: it is bound once, where the reference translator repeats it for each boundary.
    /// </summary>
    [TestClass]
    public class CoercionShapeTest : Base
    {
        #region An interval converted to another point type

        // Q10O11 and Q10O12: Java writes Union(Interval[ToDecimal(1), ToDecimal(2)], Interval[2.0, 3.0]).
        [DataTestMethod]
        [DataRow("Interval[1, 2] union Interval[2.0, 3.0]", DisplayName = "Q10O11: infix")]
        [DataRow("Union(Interval[1, 2], Interval[2.0, 3.0])", DisplayName = "Q10O12: function syntax")]
        public void Interval_Selector_Converted_To_Decimal_Converts_Each_Boundary(string expression)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var union = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Union>();
            var converted = union.operand[0].Should().BeOfType<Elm.Interval>().Subject;
            converted.Should().HaveType(SystemTypes.DecimalType.ToIntervalType());
            converted.low.Should().BeOfType<ToDecimal>().Which.operand.Should().BeLiteralInteger(1);
            converted.high.Should().BeOfType<ToDecimal>().Which.operand.Should().BeLiteralInteger(2);
            converted.lowClosed.Should().BeTrue();
            converted.highClosed.Should().BeTrue();
            converted.lowClosedExpression.Should().BeNull();
            converted.highClosedExpression.Should().BeNull();

            var result = Run<CqlInterval<decimal?>>(union, library)!;
            result.low.Should().Be(1m);
            result.high.Should().Be(3m);
            result.lowClosed.Should().BeTrue();
            result.highClosed.Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow("1.5 in Interval[null as Integer, 2]", true, true, DisplayName = "a closed null low boundary is unbounded")]
        [DataRow("1.5 in Interval(null as Integer, 2]", false, null, DisplayName = "an open null low boundary is unknown")]
        [DataRow("1.0 in Interval(1, 2]", false, false, DisplayName = "an open low boundary")]
        [DataRow("2.0 in Interval[1, 2)", true, false, DisplayName = "an open high boundary")]
        public void Interval_Selector_Converted_Keeps_Its_Closedness_And_A_Null_Boundary(string expression, bool lowClosed, bool? expected)
        {
            var library = CreateCqlToolkit().MakeLibraryFromExpression(expression);
            var @in = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<In>();
            var converted = @in.operand[1].Should().BeOfType<Elm.Interval>().Subject;
            converted.Should().HaveType(SystemTypes.DecimalType.ToIntervalType());
            converted.lowClosed.Should().Be(lowClosed);
            converted.highClosed.Should().Be(!expression.EndsWith(')'));
            converted.low.Should().BeOfType<ToDecimal>();
            converted.high.Should().BeOfType<ToDecimal>().Which.operand.Should().BeLiteralInteger(2);
            CountNodes(@in, "Property").Should().Be(0);

            Run<bool?>(@in, library).Should().Be(expected);
        }

        [TestMethod]
        public void Interval_Selector_Converted_Evaluates_Each_Boundary_Expression_Once()
        {
            // Reading the boundaries through Property low and high of the selector would repeat it, and with it each
            // boundary expression.
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Interval[1 + 1, 2 + 2] union Interval[2.0, 5.0]");
            var union = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Union>();
            var converted = union.operand[0].Should().BeOfType<Elm.Interval>().Subject;
            converted.low.Should().BeOfType<ToDecimal>().Which.operand.Should().BeOfType<Add>();
            converted.high.Should().BeOfType<ToDecimal>().Which.operand.Should().BeOfType<Add>();
            CountNodes(union, "Add").Should().Be(2);
            CountNodes(union, "Property").Should().Be(0);

            var result = Run<CqlInterval<decimal?>>(union, library)!;
            result.low.Should().Be(2m);
            result.high.Should().Be(5m);
        }

        [TestMethod]
        public void Date_Point_Within_Of_A_DateTime_Converts_The_Boundaries_Of_Its_Interval()
        {
            // W11_DtDate: Java writes In(DT1, Interval[ToDateTime(Subtract(D2, 3 days)), ToDateTime(Add(D2, 3 days))])
            // and Not(IsNull(D2)).
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2020-01-05T00:00:00.000Z within 3 days of @2020-01-03");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            var bounds = and.operand[0].Should().BeOfType<In>().Which.operand[1].Should().BeOfType<Elm.Interval>().Subject;
            bounds.Should().HaveType(SystemTypes.DateTimeType.ToIntervalType());
            bounds.low.Should().BeOfType<ToDateTime>().Which.operand.Should().BeOfType<Subtract>();
            bounds.high.Should().BeOfType<ToDateTime>().Which.operand.Should().BeOfType<Add>();
            bounds.lowClosedExpression.Should().BeNull();
            bounds.highClosedExpression.Should().BeNull();
            and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>()
                .Which.operand.Should().BeOfType<Elm.Date>();

            Run<bool?>(and, library).Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow("Interval[@2020-01-01, @2020-01-02]", typeof(ToDateTime), "2020-01-01", "2020-01-02", DisplayName = "Q11D07: Interval<Date> to Interval<DateTime>")]
        [DataRow("Interval[1, 2]", typeof(ToQuantity), "1 '1'", "2 '1'", DisplayName = "Q11D08: Interval<Integer> to Interval<Quantity>")]
        public void Interval_Selector_Converted_To_A_Choice_Converts_Each_Boundary(string interval, Type conversion, string low, string high)
        {
            var library = CreateCqlToolkit().MakeLibrary($"""
                library ChoiceArgument version '1.0.0'

                define function F(c Choice<DateTime, Quantity, Interval<DateTime>, Interval<Quantity>>): c
                define T: F({interval})
                """);
            var call = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<FunctionRef>().Subject;
            var argument = call.operand.Should().ContainSingle().Subject;
            var converted = (argument is As { operand: { } cast } ? cast : argument).Should().BeOfType<Elm.Interval>().Subject;
            converted.low.Should().BeOfType(conversion);
            converted.high.Should().BeOfType(conversion);
            converted.lowClosedExpression.Should().BeNull();
            converted.highClosedExpression.Should().BeNull();
            CountNodes(call, "Property").Should().Be(0);

            // The interval of the converted boundaries, closed at both ends.
            var result = RunDefinition<object>(library, "T");
            var (resultLow, resultHigh, lowClosed, highClosed) = result switch
            {
                CqlInterval<CqlDateTime> dateTimes => (dateTimes.low?.ToString(), dateTimes.high?.ToString(), dateTimes.lowClosed, dateTimes.highClosed),
                CqlInterval<CqlQuantity> quantities => (quantities.low?.ToString(), quantities.high?.ToString(), quantities.lowClosed, quantities.highClosed),
                _ => throw new AssertFailedException($"Expected an interval of DateTime or Quantity, but found {result?.GetType().Name ?? "null"}."),
            };
            resultLow.Should().Be(low);
            resultHigh.Should().Be(high);
            lowClosed.Should().BeTrue();
            highClosed.Should().BeTrue();
        }

        [TestMethod]
        public void Interval_Selector_Converted_Keeps_The_Errors_Reported_On_It()
        {
            CreateCqlToolkit().MakeLibraryFromExpression("Interval[1, 'a'] union Interval[2.0, 3.0]",
                ["Could not resolve call to Interval(Integer, String)*"]);
        }

        // Intervals that are not selectors, passed to F, whose operand is an Interval<Decimal>: a function call, a
        // parameter, an expression reference, an if and an alias, each also null where it can be.
        private const string NotASelectorLibrary = """
            library NotASelector version '1.0.0'

            parameter P Interval<Integer> default Interval[1, 2]
            parameter Q Interval<Integer>

            define function F(i Interval<Decimal>): i
            define function I(n Integer): if n is null then null else Interval[1, n]
            define E: Interval[1, 2]
            define B: true
            define Call: F(I(2))
            define NullCall: F(I(null))
            define Parameter: F(P)
            define NullParameter: F(Q)
            define Reference: F(E)
            define Conditional: F(if B then I(2) else null)
            define NullConditional: F(if B then null else I(2))
            define Alias: (E) A return F(A)
            """;

        [DataTestMethod]
        [DataRow("Call", "FunctionRef", 1, DisplayName = "a function call")]
        [DataRow("Parameter", "ParameterRef", 1, DisplayName = "a parameter")]
        [DataRow("Reference", "ExpressionRef", 1, DisplayName = "an expression reference")]
        [DataRow("Conditional", "If", 2, DisplayName = "an if")]
        public void Interval_That_Is_Not_A_Selector_Is_Bound_Once_And_Read_Through_Its_Boundary_Properties(
            string definition, string sourceType, int occurrences)
        {
            // Its boundaries and closedness are read through Property low, high, lowClosed and highClosed, as the
            // reference translator does, but of an alias: the interval is the single source of a query, so it is
            // written, and evaluated, once.
            var library = CreateCqlToolkit().MakeLibrary(NotASelectorLibrary);
            var call = library.statements.Single(d => d.name == definition).expression.Should().BeOfType<FunctionRef>().Subject;
            var query = AssertBoundOnce(call.operand.Should().ContainSingle().Subject);
            query.source[0].expression.GetType().Name.Should().Be(sourceType);
            // The source appears once; an If source is counted together with the guard of the null interval.
            CountNodes(query, sourceType).Should().Be(occurrences);

            var result = RunDefinition<CqlInterval<decimal?>>(library, definition)!;
            result.low.Should().Be(1m);
            result.lowClosed.Should().BeTrue();
            result.high.Should().Be(2m);
            result.highClosed.Should().BeTrue();
        }

        [DataTestMethod]
        [DataRow("NullCall", DisplayName = "a function call")]
        [DataRow("NullParameter", DisplayName = "a parameter")]
        [DataRow("NullConditional", DisplayName = "an if")]
        public void Interval_That_Is_Not_A_Selector_Converts_Null_To_Null(string definition)
        {
            // Not to an interval with null boundaries and closedness.
            var library = CreateCqlToolkit().MakeLibrary(NotASelectorLibrary);
            var call = library.statements.Single(d => d.name == definition).expression.Should().BeOfType<FunctionRef>().Subject;
            AssertBoundOnce(call.operand.Should().ContainSingle().Subject);

            RunDefinition<CqlInterval<decimal?>>(library, definition).Should().BeNull();
        }

        [TestMethod]
        public void Interval_That_Is_Not_A_Selector_Can_Be_An_Alias_Of_An_Enclosing_Query()
        {
            var library = CreateCqlToolkit().MakeLibrary(NotASelectorLibrary);
            var outer = library.statements.Single(d => d.name == "Alias").expression.Should().BeOfType<Query>().Subject;
            var call = outer.@return.expression.Should().BeOfType<FunctionRef>().Subject;
            var query = AssertBoundOnce(call.operand.Should().ContainSingle().Subject);
            query.source[0].expression.Should().BeOfType<AliasRef>().Which.name.Should().Be("A");

            var result = RunDefinition<CqlInterval<decimal?>>(library, "Alias")!;
            result.low.Should().Be(1m);
            result.high.Should().Be(2m);
        }

        [DataTestMethod]
        [DataRow(true, DisplayName = "a backend that allows an alias to be redefined")]
        [DataRow(false, DisplayName = "a backend that does not allow an alias to be redefined")]
        public void Interval_That_Is_Not_A_Selector_Is_Bound_Once_Inside_A_Query(bool allowScopeRedefinition)
        {
            // The source reads the enclosing query's alias X; it is evaluated outside the query it is the source of,
            // and that query's own alias differs from X, so a backend that refuses to redefine an alias compiles it.
            var config = ElmToolkitConfig.Default with { AllowScopeRedefinition = allowScopeRedefinition };
            var library = CreateCqlToolkit().MakeLibrary("""
                library SameAlias version '1.0.0'

                define function I(n Integer): Interval[1, n]
                define T: ({ 1, 2, 3 }) X where 1.5 in I(X)
                define W: ({ 1, 2, 3 }) X with ({ 2, 3 }) Y such that 1.5 in I(Y) and X = Y
                """);
            var where = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<Query>().Which.where;
            var query = AssertBoundOnce(where.Should().BeOfType<In>().Which.operand[1]);
            query.source[0].expression.Should().BeOfType<FunctionRef>().Which.operand.Should().ContainSingle()
                .Which.Should().BeOfType<AliasRef>().Which.name.Should().Be("X");

            RunDefinition<IEnumerable<int?>>(library, "T", config).Should().Equal(2, 3);
            RunDefinition<IEnumerable<int?>>(library, "W", config).Should().Equal(2, 3);
        }

        [DataTestMethod]
        [DataRow(true, DisplayName = "a backend that allows an alias to be redefined")]
        [DataRow(false, DisplayName = "a backend that does not allow an alias to be redefined")]
        public void Interval_That_Is_Not_A_Selector_Is_Bound_Once_Inside_A_Converted_List(bool allowScopeRedefinition)
        {
            // Converting a list of intervals binds each element as X, and each element is an interval that is not a
            // selector, bound again under an alias of its own.
            var config = ElmToolkitConfig.Default with { AllowScopeRedefinition = allowScopeRedefinition };
            var library = CreateCqlToolkit().MakeLibrary("""
                library ListOfIntervals version '1.0.0'

                define function L(l List<Interval<Decimal>>): l
                define E: { Interval[1, 2], Interval[3, 4] }
                define T: L(E)
                """);
            var list = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<FunctionRef>()
                .Which.operand.Should().ContainSingle().Which.Should().BeOfType<Query>().Subject;
            var query = AssertBoundOnce(list.@return.expression);
            query.source[0].expression.Should().BeOfType<AliasRef>().Which.name.Should().Be("X");

            var result = RunDefinition<IEnumerable<CqlInterval<decimal?>>>(library, "T", config)!.ToList();
            result.Should().HaveCount(2);
            (result[0].low, result[0].high, result[0].lowClosed, result[0].highClosed).Should().Be((1m, 2m, true, true));
            (result[1].low, result[1].high, result[1].lowClosed, result[1].highClosed).Should().Be((3m, 4m, true, true));
        }

        // Asserts that a converted interval that is not a selector is the single source of a query whose return reads
        // its boundaries and closedness through properties of the alias, and is null when the source is null. Returns
        // that query.
        private static Query AssertBoundOnce(Expression expression)
        {
            var query = expression.Should().BeOfType<Query>().Subject;
            query.Should().HaveType(SystemTypes.DecimalType.ToIntervalType());
            var source = query.source.Should().ContainSingle().Subject;
            query.let.Should().BeNullOrEmpty();
            query.relationship.Should().BeNullOrEmpty();
            query.where.Should().BeNull();
            query.@return.distinct.Should().BeFalse();
            var guard = query.@return.expression.Should().BeOfType<If>().Subject;
            guard.condition.Should().BeOfType<IsNull>().Which.operand.Should().BeOfType<AliasRef>().Which.name.Should().Be(source.alias);
            var converted = guard.@else.Should().BeOfType<Elm.Interval>().Subject;
            readsAlias(converted.low.Should().BeOfType<ToDecimal>().Which.operand, "low");
            readsAlias(converted.high.Should().BeOfType<ToDecimal>().Which.operand, "high");
            readsAlias(converted.lowClosedExpression, "lowClosed");
            readsAlias(converted.highClosedExpression, "highClosed");
            return query;

            void readsAlias(Expression? read, string path)
            {
                var property = read.Should().BeOfType<Property>().Subject;
                property.path.Should().Be(path);
                property.source.Should().BeOfType<AliasRef>().Which.name.Should().Be(source.alias);
            }
        }

        #endregion

        #region An argument of an operand declared Any

        [TestMethod]
        public void Within_Guard_Passes_The_Point_To_IsNull_Without_A_Cast()
        {
            // W01_DtDt: Java writes Not(IsNull(DT2)).
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2020-01-05T00:00:00.000Z within 3 days of @2020-01-03T00:00:00.000Z");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>()
                .Which.operand.Should().BeOfType<Elm.DateTime>();
            CountNodes(and, "As").Should().Be(0);

            Run<bool?>(and, library).Should().BeTrue();
        }

        [TestMethod]
        public void Within_Start_Of_An_Interval_Passes_The_Start_To_IsNull_Without_A_Cast()
        {
            // W21_DtStartIv: Java writes Not(IsNull(Start(IvB))).
            var library = CreateCqlToolkit().MakeLibraryFromExpression("@2020-01-03 within 3 days of start Interval[@2020-01-01, @2020-01-31]");
            var and = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<And>();
            and.operand[1].Should().BeOfType<Not>().Which.operand.Should().BeOfType<IsNull>()
                .Which.operand.Should().BeOfType<Start>();

            Run<bool?>(and, library).Should().BeTrue();
        }

        [TestMethod]
        public void Within_A_Choice_Property_Passes_It_To_IsNull_Without_A_Cast()
        {
            // W72_FhirDtOnsetChoice: Java writes Not(IsNull(Property .onset(C))).
            var library = CreateCqlToolkit().AddFHIRHelpers().MakeLibrary("""
                library WithinChoice version '1.0.0'
                using FHIR version '4.0.1'
                include FHIRHelpers version '4.0.1'

                context Patient

                define T: [Condition] C where @2020-01-01T00:00:00.000Z within 3 days of C.onset
                """);
            var where = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<Query>().Which.where;
            var isNull = where.Should().BeOfType<And>().Which.operand[1].Should().BeOfType<Not>()
                .Which.operand.Should().BeOfType<IsNull>().Subject;
            isNull.operand.Should().NotBeOfType<As>();
        }

        [TestMethod]
        [DataRow("descendants")]
        [DataRow("descendents")]
        public void Descendents_Takes_Its_Operand_Without_A_Cast(string method)
        {
            // Q5C02: Java writes Descendents(Tuple(...)).
            var library = CreateCqlToolkit().MakeLibraryFromExpression("Tuple { a: 1, b: Tuple { c: 'x' } }." + method + "()");
            var descendents = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<Descendents>();
            descendents.source.Should().BeOfType<Elm.Tuple>();
        }

        [TestMethod]
        public void ConvertsToInteger_Takes_Its_Operand_Without_A_Cast()
        {
            // Q10E26: Java writes ConvertsToInteger('1').
            var library = CreateCqlToolkit().MakeLibraryFromExpression("ConvertsToInteger('1')");
            var convertsTo = library.Should().BeACorrectlyInitializedLibraryWithStatementOfType<ConvertsToInteger>();
            convertsTo.operand.Should().BeLiteralString("1");

            AssertResult(convertsTo, true);
        }

        [DataTestMethod]
        [DataRow("1", false)]
        [DataRow("null", true)]
        public void Choice_Is_Null_Takes_Its_Operand_Without_A_Cast(string argument, bool expected)
        {
            // Q11G28: Java writes IsNull(c).
            var library = CreateCqlToolkit().MakeLibrary($"""
                library ChoiceIsNull version '1.0.0'

                define function F(c Choice<Integer, String>): c is null
                define T: F({argument})
                """);
            var function = library.statements.OfType<FunctionDef>().Single(d => d.name == "F");
            function.expression.Should().BeOfType<IsNull>().Which.operand.Should().BeOfType<OperandRef>();

            RunDefinition<bool?>(library, "T").Should().Be(expected);
        }

        [TestMethod]
        public void Function_Operand_Declared_Any_Takes_Its_Argument_Without_A_Cast()
        {
            var library = CreateCqlToolkit().MakeLibrary("""
                library AnyOperand version '1.0.0'

                define function G(x Any): x is null
                define T: G(1)
                """);
            var call = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<FunctionRef>().Subject;
            call.operand.Should().ContainSingle().Which.Should().BeLiteralInteger(1);
            // The signature still names the overload called: G(Any).
            call.signature.Should().ContainSingle().Which.Should().Be(SystemTypes.AnyType);

            RunDefinition<bool?>(library, "T").Should().BeFalse();
        }

        [TestMethod]
        public void Overloaded_Function_With_An_Operand_Declared_Any_Is_Called_By_Its_Signature()
        {
            // An Integer does not convert to a String, so G(1) calls G(Any); the signature names it, so that the
            // compiler picks that overload, not the one the argument's own type would suggest.
            var library = CreateCqlToolkit().MakeLibrary("""
                library AnyOverload version '1.0.0'

                define function G(x Any): 'any'
                define function G(x String): 'string'
                define T: G(1)
                """);
            var call = library.statements.Single(d => d.name == "T").expression.Should().BeOfType<FunctionRef>().Subject;
            call.operand.Should().ContainSingle().Which.Should().BeLiteralInteger(1);
            call.signature.Should().ContainSingle().Which.Should().Be(SystemTypes.AnyType);

            RunDefinition<string>(library, "T").Should().Be("any");
        }

        #endregion

        #region An argument of a subtype

        // The reference translator writes no cast where a value of a subtype is passed to a function: a Communication for a
        // DomainResource (DRCommunicationWithPhysicianManagingDiabetesFHIR, line 110) or a SimpleQuantity for a Quantity.
        [DataTestMethod]
        [DataRow("id(Communication { id: id { value: 'c1' } })", "DomainResource", DisplayName = "a resource for a DomainResource")]
        [DataRow("(Communication { id: id { value: 'c1' } }).fluentId()", "DomainResource", DisplayName = "a resource for a DomainResource, called fluently")]
        [DataRow("quantity(Age { unit: string { value: 'c1' } })", "Quantity", DisplayName = "an Age for a Quantity")]
        [DataRow("quantity(SimpleQuantity { unit: string { value: 'c1' } })", "Quantity", DisplayName = "a SimpleQuantity for a Quantity")]
        public void Function_Argument_Of_A_Subtype_Is_Passed_Without_A_Cast(string call, string declaredType)
        {
            var library = MakeSubtypeArgumentLibrary(call);
            var function = library.ShouldDefine<ExpressionDef>("T").expression.Should().BeOfType<FunctionRef>().Subject;
            function.operand.Should().ContainSingle().Which.Should().BeOfType<Instance>();
            // The signature names the declared type, not the type of the argument.
            function.signature.Should().ContainSingle().Which.Should().BeOfType<NamedTypeSpecifier>()
                .Which.name.Name.Should().Be($"{{http://hl7.org/fhir}}{declaredType}");

            RunDefinition<string>(library, "T").Should().Be("c1");
        }

        // The class of a positiveInt does not derive from that of an integer, so the ELM-to-C# compiler needs the cast.
        [DataTestMethod]
        [DataRow("number(positiveInt { value: 1 })", DisplayName = "a positiveInt for an integer")]
        [DataRow("ids({ Communication { id: id { value: 'c1' } } })", DisplayName = "a list of a resource for a list of DomainResource")]
        public void Function_Argument_Of_A_Subtype_Is_Still_Cast(string call)
        {
            var library = MakeSubtypeArgumentLibrary(call);
            var function = library.ShouldDefine<ExpressionDef>("T").expression.Should().BeOfType<FunctionRef>().Subject;
            CountNodes(function, "As").Should().Be(1);

            RunDefinition<string>(library, "T").Should().Be("c1");
        }

        // The class of a Timing does not derive from that of a BackboneElement either. The value is not asserted, because it
        // is wrong: the ELM-to-C# compiler makes the cast null.
        [TestMethod]
        public void Function_Argument_For_A_BackboneElement_Is_Still_Cast()
        {
            var library = MakeSubtypeArgumentLibrary("backbone(Timing { id: 'c1' })");
            var function = library.ShouldDefine<ExpressionDef>("T").expression.Should().BeOfType<FunctionRef>().Subject;
            CountNodes(function, "As").Should().Be(1);
        }

        private Library MakeSubtypeArgumentLibrary(string call)
        {
            var library = CreateCqlToolkit().MakeLibrary($$"""
                library SubtypeArgument version '1.0.0'
                using FHIR version '4.0.1'

                define function id(r DomainResource): r.id.value
                define fluent function fluentId(r DomainResource): r.id.value
                define function ids(l List<DomainResource>): First(l L return L.id.value)
                define function quantity(q Quantity): q.unit.value
                define function backbone(b BackboneElement): b.id
                define function number(i integer): 'c' + ToString(i.value)
                define T: {{call}}
                """);
            library.ShouldSucceed();
            return library;
        }

        // The C# call has no signature, so without the cast C# would choose the overload: by the class of the argument, which
        // a SimpleQuantity shares with a MoneyQuantity, or not at all, where no overload is the better one for each argument.
        [DataTestMethod]
        [DataRow("s(SimpleQuantity { unit: string { value: 'a' } })", "element", 1, DisplayName = "another overload for the class of the argument")]
        [DataRow("Helper.s(SimpleQuantity { unit: string { value: 'a' } })", "element", 1, DisplayName = "another overload in another library")]
        [DataRow("f(Communication { id: id { value: 'a' } }, Quantity { unit: string { value: 'a' } })", "first", 1, DisplayName = "no better overload")]
        [DataRow("c(Communication { id: id { value: 'a' } }, 'a')", "string", 1, DisplayName = "an overload whose canonical takes a String")]
        [DataRow("\"get id\"(Communication { id: id { value: 'a' } })", "right", 1, DisplayName = "a function of the same C# name")]
        [DataRow("x(Communication { id: id { value: 'a' } })", "resource", 0, DisplayName = "an overload that takes an element")]
        [DataRow("x(Age { unit: string { value: 'a' } })", "element", 0, DisplayName = "an overload that takes a resource")]
        [DataRow("k(Communication { id: id { value: 'a' } }, 'a')", "string", 0, DisplayName = "an overload that takes another kind of argument")]
        [DataRow("k({ Communication { id: id { value: 'a' } } }, Patient { id: id { value: 'a' } })", "list", 0, DisplayName = "an overload that takes a list")]
        public void Argument_Of_A_Subtype_Is_Cast_Where_Another_Overload_Could_Apply(string call, string expected, int casts)
        {
            const string functions = """
                define function s(e Element): 'element'
                define function s(m MoneyQuantity): 'money'
                define function f(r Resource, q Quantity): 'first'
                define function f(r DomainResource, e Element): 'second'
                define function c(r DomainResource, s String): 'string'
                define function c(r Communication, u canonical): 'canonical'
                define function "get id"(r DomainResource): 'right'
                define function "get_id"(r Communication): 'wrong'
                define function x(r DomainResource): 'resource'
                define function x(e Element): 'element'
                define function k(r DomainResource, s String): 'string'
                define function k(r DomainResource, o Resource): 'resource'
                define function k(l List<Communication>, o Resource): 'list'
                """;
            var toolkit = CreateCqlToolkit();
            var helper = toolkit.MakeLibrary($$"""
                library Helper version '1.0.0'
                using FHIR version '4.0.1'

                {{functions}}
                """);
            var library = toolkit.MakeLibrary($$"""
                library SubtypeOverload version '1.0.0'
                using FHIR version '4.0.1'
                include Helper version '1.0.0'

                {{functions}}
                define T: {{call}}
                """);
            library.ShouldSucceed();
            CountNodes(library.ShouldDefine<ExpressionDef>("T").expression, "As").Should().Be(casts);

            CreateElmToolkit()
                .AddElmLibraries(helper, library)
                .UseLibrarySetInvoker(invoker =>
                    invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(), library.VersionedLibraryIdentifier!, "T").Should().Be(expected));
        }

        [TestMethod]
        public void Argument_Of_A_Subtype_Is_Cast_Where_An_Overload_Takes_A_Model_Type_With_The_Class_Of_A_System_Type()
        {
            // The class of a NotDoneRecorded is that of a System.DateTime.
            var library = CreateCqlToolkit(Models: [CqlModel.ElmR1, CqlModel.Fhir401, CqlModel.QICore600]).MakeLibrary("""
                library SubtypeOfSystemType version '1.0.0'
                using QICore version '6.0.0'

                define function f(r DomainResource, d DateTime): 'right'
                define function f(r Encounter, n NotDoneRecorded): 'wrong'
                define T: f(First([Encounter]), @2020-01-01T00:00:00.0)
                """);
            library.ShouldSucceed();

            RunDefinition<string>(library, "T").Should().Be("right");
        }

        [TestMethod]
        public void Argument_Of_A_Subtype_Is_Passed_Without_A_Cast_In_A_Function_And_A_Parameter_Default()
        {
            var toolkit = CreateCqlToolkit();
            toolkit.MakeLibrary("""
                library SubtypeArgumentHelper version '1.0.0'
                using FHIR version '4.0.1'

                define function id(r DomainResource): r.id.value
                """);
            var library = toolkit.MakeLibrary("""
                library SubtypeArgumentPlaces version '1.0.0'
                using FHIR version '4.0.1'
                include SubtypeArgumentHelper version '1.0.0' called Helper

                parameter P default Helper.id(Communication { id: id { value: 'c1' } })
                define function idOf(c Communication): Helper.id(c)
                """);
            foreach (var expression in new[] { library.parameters.Single().@default, library.ShouldDefine<FunctionDef>("idOf").expression })
            {
                expression.Should().BeOfType<FunctionRef>();
                CountNodes(expression, "As").Should().Be(0);
            }
        }

        // Whether the cast is needed depends on every function of the library, also on those declared after the call.
        private static readonly string[] OverloadsForOneClass =
        [
            "define function s(e Element): 'element'",
            "define function s(m MoneyQuantity): 'money'",
        ];

        private const string CallInDefinition = "define T: s(SimpleQuantity { unit: string { value: 'a' } })";

        private const string CallInFunction = """
            define T: caller(SimpleQuantity { unit: string { value: 'a' } })
            define function caller(q SimpleQuantity): s(q)
            """;

        [DataTestMethod]
        [DataRow(CallInDefinition, "T", false, DisplayName = "in a definition")]
        [DataRow(CallInDefinition, "T", true, DisplayName = "in a definition, overloads reversed")]
        [DataRow(CallInFunction, "caller", false, DisplayName = "in a function")]
        [DataRow(CallInFunction, "caller", true, DisplayName = "in a function, overloads reversed")]
        public void Argument_Of_A_Subtype_Is_Cast_Where_The_Overloads_Are_Declared_After_The_Call(string callers, string caller, bool reversed)
        {
            var library = CreateCqlToolkit().MakeLibrary($$"""
                library SubtypeOverloadsLater version '1.0.0'
                using FHIR version '4.0.1'

                {{callers}}
                {{string.Join("\n", reversed ? OverloadsForOneClass.Reverse() : OverloadsForOneClass)}}
                """);
            library.ShouldSucceed();
            CountNodes(library.statements.Single(statement => statement.name == caller).expression, "As").Should().Be(1);

            RunDefinition<string>(library, "T").Should().Be("element");
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Argument_Of_A_Subtype_Is_Cast_Where_An_Included_Library_Has_The_Overloads(bool reversed)
        {
            var toolkit = CreateCqlToolkit();
            var helper = toolkit.MakeLibrary($$"""
                library Helper version '1.0.0'
                using FHIR version '4.0.1'

                {{string.Join("\n", reversed ? OverloadsForOneClass.Reverse() : OverloadsForOneClass)}}
                """);
            var library = toolkit.MakeLibrary("""
                library SubtypeOverloadsIncluded version '1.0.0'
                using FHIR version '4.0.1'
                include Helper version '1.0.0'

                parameter P default Helper.s(SimpleQuantity { unit: string { value: 'a' } })
                define InParameter: P
                define InDefinition: Helper.s(SimpleQuantity { unit: string { value: 'a' } })
                define InFunction: caller(SimpleQuantity { unit: string { value: 'a' } })
                define function caller(q SimpleQuantity): Helper.s(q)
                """);
            library.ShouldSucceed();
            CountNodes(library.parameters.Single().@default, "As").Should().Be(1);
            CountNodes(library.ShouldDefine<ExpressionDef>("InDefinition").expression, "As").Should().Be(1);
            CountNodes(library.ShouldDefine<FunctionDef>("caller").expression, "As").Should().Be(1);

            CreateElmToolkit()
                .AddElmLibraries(helper, library)
                .UseLibrarySetInvoker(invoker =>
                {
                    foreach (var name in new[] { "InParameter", "InDefinition", "InFunction" })
                        invoker.InvokeLibraryDefinition(FhirCqlContext.ForBundle(), library.VersionedLibraryIdentifier!, name).Should().Be("element", because: name);
                });
        }

        // A parameter default cannot reference a function of its own library (author's guide, Parameters), with or without
        // another overload and in either order, so no cast is taken off there with only some of the functions known.
        [DataTestMethod]
        [DataRow(0)]
        [DataRow(0, 1)]
        [DataRow(1, 0)]
        public void Parameter_Default_Does_Not_Resolve_A_Function_Of_Its_Own_Library(params int[] overloads)
        {
            CreateCqlToolkit().MakeLibrary($$"""
                library SubtypeOverloadsOfParameter version '1.0.0'
                using FHIR version '4.0.1'

                parameter P default s(SimpleQuantity { unit: string { value: 'a' } })
                {{string.Join("\n", overloads.Select(overload => OverloadsForOneClass[overload]))}}
                """, "Could not resolve call to s({http://hl7.org/fhir}SimpleQuantity).");
        }

        [TestMethod]
        public void Casts_Around_Arguments_Do_Not_Depend_On_The_Order_Of_The_Definitions()
        {
            string[] definitions =
            [
                .. OverloadsForOneClass,
                "define function x(r DomainResource): 'resource'",
                "define function x(e Element): 'element'",
                "define function \"get id\"(r DomainResource): 'right'",
                "define function \"get_id\"(r Communication): 'other'",
                "define function caller(q SimpleQuantity): s(q) + x(q)",
                "define Kept: s(SimpleQuantity { unit: string { value: 'a' } })",
                "define KeptForName: \"get id\"(Communication { id: id { value: 'a' } })",
                "define Removed: x(Communication { id: id { value: 'a' } })",
                "define Through: caller(SimpleQuantity { unit: string { value: 'a' } })",
            ];
            var written = elmByDefinition(definitions);
            var reversed = elmByDefinition(definitions.Reverse());

            reversed.Should().BeEquivalentTo(written);
            foreach (var (name, casts) in new[] { ("caller", 1), ("Kept", 1), ("KeptForName", 1), ("Removed", 0) })
                Regex.Count(written[name], "\"type\":\"As\"").Should().Be(casts, because: name);

            Dictionary<string, string> elmByDefinition(IEnumerable<string> texts)
            {
                var library = CreateCqlToolkit().MakeLibrary($$"""
                    library SubtypeOrder version '1.0.0'
                    using FHIR version '4.0.1'

                    {{string.Join("\n", texts)}}
                    """);
                library.ShouldSucceed();
                return library.statements
                    .Where(statement => statement is not FunctionDef { name: not "caller" })
                    .ToDictionary(statement => statement.name, statement => WithoutIdsAndLocators(statement.expression).ToJsonString());
            }
        }

        [TestMethod]
        public void Cast_The_Author_Writes_Around_An_Argument_Is_Kept()
        {
            var library = MakeSubtypeArgumentLibrary("id((Communication { id: id { value: 'c1' } }) as DomainResource)");
            CountNodes(library.ShouldDefine<ExpressionDef>("T").expression, "As").Should().Be(1);

            RunDefinition<string>(library, "T").Should().Be("c1");
        }

        #endregion

        // The number of nodes of an ELM type in the JSON of an expression.
        private static int CountNodes(Expression expression, string type) =>
            Regex.Count(WithoutIdsAndLocators(expression).ToJsonString(), $"\"type\":\"{type}\"");
    }
}
