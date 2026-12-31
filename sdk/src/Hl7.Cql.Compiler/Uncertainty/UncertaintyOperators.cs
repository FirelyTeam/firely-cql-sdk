/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Compiler.Uncertainty;

using Hl7.Cql.Elm;

/// <summary>What an operator does with an operand that is, or holds, an uncertainty.</summary>
internal enum OperandUse
{
    /// <summary>The operator takes the operand as it is.</summary>
    Keeps,

    /// <summary>The operator takes the operand as it is when it works on a list, and needs one value when it works on an interval.</summary>
    KeepsInList,

    /// <summary>The operator needs one value: a wider uncertainty is null.</summary>
    OneValue,

    /// <summary>The operator needs one value for every element of the operand: with a wider one the result is null.</summary>
    EveryValue,

    /// <summary>
    /// The operator needs one value and gives a null operand a meaning of its own, so with a wider uncertainty it is
    /// the result that is null, not the operand.
    /// </summary>
    NullResult,
}

/// <summary>How the shape of an operator's result follows from the shapes of the operands that it keeps.</summary>
internal enum ResultRule
{
    /// <summary>The result never holds an uncertainty.</summary>
    None,

    /// <summary>The result is an uncertainty when a duration, difference or age is.</summary>
    Source,

    /// <summary>The result is an uncertainty when an operand is one, or is a list of them.</summary>
    Integer,

    /// <summary>The result is one of the operands, or has the elements of them.</summary>
    Operands,

    /// <summary>The result is an element of an operand.</summary>
    Element,

    /// <summary>The result is a list of the operands.</summary>
    List,

    /// <summary><see cref="UncertaintyAnalyzer"/> works the result out: it depends on scopes, definitions or types.</summary>
    Structure,

    /// <summary>The compiler has no translation of the operator.</summary>
    NotTranslated,
}

/// <summary>
/// An operand, or a group of operands, of an ELM operator: the ELM property that holds it (<c>startIndex</c>), its
/// place when the operands of one property differ (<c>operand[1]</c>), or the path to it through the clauses of the
/// operator (<c>caseItem.when</c>).
/// </summary>
internal sealed record OperandRule(string Path, OperandUse Use, Func<Expression, IEnumerable<Expression?>> Read);

/// <summary>What an ELM operator does with uncertainties.</summary>
internal sealed record OperatorRule(ResultRule Result, IReadOnlyList<OperandRule> Operands)
{
    /// <summary>What the operator does with the operand at <paramref name="path"/>.</summary>
    public OperandUse UseOf(string path) => Operands.First(operand => operand.Path == path).Use;
}

/// <summary>
/// The rule of every ELM operator for an operand that is, or holds, an uncertainty. An operator that is not in the
/// table has no rule, and a unit test fails for it.
/// </summary>
internal static class UncertaintyOperators
{
    private static readonly Dictionary<Type, OperatorRule> Rules = [];

    /// <summary>The operators that have a rule, with that rule.</summary>
    public static IReadOnlyDictionary<Type, OperatorRule> All => Rules;

    /// <summary>The rule of the operator that <paramref name="expression"/> is, or <see langword="null"/> when it has none.</summary>
    public static OperatorRule? RuleFor(Expression expression)
    {
        for (Type? type = expression.GetType(); type is not null; type = type.BaseType)
        {
            if (Rules.TryGetValue(type, out var rule))
                return rule;
        }

        return null;
    }

    static UncertaintyOperators()
    {
        // Durations, differences and ages: their operands are dates and times.
        Unary<CalculateAge>(ResultRule.Source, OperandUse.OneValue);
        Binary<CalculateAgeAt>(ResultRule.Source, OperandUse.OneValue);
        Binary<DurationBetween>(ResultRule.Source, OperandUse.OneValue);
        Binary<DifferenceBetween>(ResultRule.Source, OperandUse.OneValue);

        // Arithmetic that has a range as its result.
        Binary<Add>(ResultRule.Integer, OperandUse.Keeps);
        Binary<Subtract>(ResultRule.Integer, OperandUse.Keeps);
        Binary<Multiply>(ResultRule.Integer, OperandUse.Keeps);
        Binary<TruncatedDivide>(ResultRule.Integer, OperandUse.Keeps);
        Unary<Negate>(ResultRule.Integer, OperandUse.Keeps);
        Unary<Abs>(ResultRule.Integer, OperandUse.Keeps);
        Aggregate<Sum>(ResultRule.Integer, OperandUse.Keeps);

        // Arithmetic that has one value, or null, as its result.
        Binary<Modulo>(ResultRule.None, OperandUse.Keeps);
        Binary<Divide>(ResultRule.None, OperandUse.OneValue);
        Binary<Power>(ResultRule.None, OperandUse.OneValue);
        Binary<Log>(ResultRule.None, OperandUse.OneValue);
        Unary<Ln>(ResultRule.None, OperandUse.OneValue);
        Unary<Exp>(ResultRule.None, OperandUse.OneValue);
        Unary<Ceiling>(ResultRule.None, OperandUse.OneValue);
        Unary<Floor>(ResultRule.None, OperandUse.OneValue);
        Unary<Truncate>(ResultRule.None, OperandUse.OneValue);
        Unary<Successor>(ResultRule.None, OperandUse.OneValue);
        Unary<Predecessor>(ResultRule.None, OperandUse.OneValue);
        Unary<Precision>(ResultRule.None, OperandUse.OneValue);
        Add<Round>(ResultRule.None,
                   One<Round>(nameof(Round.operand), OperandUse.OneValue, e => e.operand),
                   One<Round>(nameof(Round.precision), OperandUse.NullResult, e => e.precision));
        Boundary<LowBoundary>();
        Boundary<HighBoundary>();

        // Comparison.
        Binary<Equal>(ResultRule.None, OperandUse.Keeps);
        Binary<NotEqual>(ResultRule.None, OperandUse.Keeps);
        Binary<Equivalent>(ResultRule.None, OperandUse.Keeps);
        Binary<Less>(ResultRule.None, OperandUse.Keeps);
        Binary<LessOrEqual>(ResultRule.None, OperandUse.Keeps);
        Binary<Greater>(ResultRule.None, OperandUse.Keeps);
        Binary<GreaterOrEqual>(ResultRule.None, OperandUse.Keeps);

        // Membership and inclusion.
        Binary<In>(ResultRule.None, OperandUse.Keeps);
        Binary<Contains>(ResultRule.None, OperandUse.Keeps);
        Binary<Includes>(ResultRule.None, OperandUse.Keeps);
        Binary<IncludedIn>(ResultRule.None, OperandUse.Keeps);
        Binary<ProperIn>(ResultRule.None, OperandUse.KeepsInList);
        Binary<ProperContains>(ResultRule.None, OperandUse.KeepsInList);
        Binary<ProperIncludes>(ResultRule.None, OperandUse.KeepsInList);
        Binary<ProperIncludedIn>(ResultRule.None, OperandUse.KeepsInList);

        // Null and type testing, logic and conditionals.
        Unary<IsNull>(ResultRule.None, OperandUse.Keeps);
        Unary<IsTrue>(ResultRule.None, OperandUse.Keeps);
        Unary<IsFalse>(ResultRule.None, OperandUse.Keeps);
        Unary<Is>(ResultRule.None, OperandUse.Keeps);
        Unary<As>(ResultRule.Operands, OperandUse.Keeps);
        Nary<Coalesce>(ResultRule.Structure, OperandUse.Keeps);
        Binary<And>(ResultRule.None, OperandUse.OneValue);
        Binary<Or>(ResultRule.None, OperandUse.OneValue);
        Binary<Xor>(ResultRule.None, OperandUse.OneValue);
        Binary<Implies>(ResultRule.None, OperandUse.OneValue);
        Unary<Not>(ResultRule.None, OperandUse.OneValue);
        Add<If>(ResultRule.Operands,
                One<If>(nameof(If.condition), OperandUse.OneValue, e => e.condition),
                One<If>(nameof(If.then), OperandUse.Keeps, e => e.then),
                One<If>(nameof(If.@else), OperandUse.Keeps, e => e.@else));
        Add<Case>(ResultRule.Structure,
                  One<Case>(nameof(Case.comparand), OperandUse.Keeps, e => e.comparand),
                  Many<Case>($"{nameof(Case.caseItem)}.{nameof(CaseItem.when)}", OperandUse.Keeps, e => e.caseItem?.Select(item => item.when)),
                  Many<Case>($"{nameof(Case.caseItem)}.{nameof(CaseItem.then)}", OperandUse.Keeps, e => e.caseItem?.Select(item => item.then)),
                  One<Case>(nameof(Case.@else), OperandUse.Keeps, e => e.@else));

        // Conversion.
        Unary<Convert>(ResultRule.None, OperandUse.OneValue);
        Unary<CanConvert>(ResultRule.None, OperandUse.OneValue);
        Unary<ToBoolean>(ResultRule.None, OperandUse.OneValue);
        Unary<ToConcept>(ResultRule.None, OperandUse.OneValue);
        Unary<ToDate>(ResultRule.None, OperandUse.OneValue);
        Unary<ToDateTime>(ResultRule.None, OperandUse.OneValue);
        Unary<ToDecimal>(ResultRule.None, OperandUse.OneValue);
        Unary<ToInteger>(ResultRule.None, OperandUse.OneValue);
        Unary<ToLong>(ResultRule.None, OperandUse.OneValue);
        Unary<ToQuantity>(ResultRule.None, OperandUse.OneValue);
        Unary<ToRatio>(ResultRule.None, OperandUse.OneValue);
        Unary<ToString>(ResultRule.None, OperandUse.OneValue);
        Unary<ToTime>(ResultRule.None, OperandUse.OneValue);
        Unary<ToChars>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToBoolean>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToDate>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToDateTime>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToDecimal>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToInteger>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToLong>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToQuantity>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToRatio>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToString>(ResultRule.None, OperandUse.OneValue);
        Unary<ConvertsToTime>(ResultRule.None, OperandUse.OneValue);
        Binary<ConvertQuantity>(ResultRule.None, OperandUse.OneValue);
        Binary<CanConvertQuantity>(ResultRule.None, OperandUse.OneValue);

        // Strings.
        Nary<Concatenate>(ResultRule.None, OperandUse.OneValue);
        Unary<Upper>(ResultRule.None, OperandUse.OneValue);
        Unary<Lower>(ResultRule.None, OperandUse.OneValue);
        Binary<StartsWith>(ResultRule.None, OperandUse.OneValue);
        Binary<EndsWith>(ResultRule.None, OperandUse.OneValue);
        Binary<Matches>(ResultRule.None, OperandUse.OneValue);
        Add<ReplaceMatches>(ResultRule.None, Many<ReplaceMatches>("operand", OperandUse.OneValue, e => e.operand));
        Add<Combine>(ResultRule.None,
                     One<Combine>(nameof(Combine.source), OperandUse.OneValue, e => e.source),
                     One<Combine>(nameof(Combine.separator), OperandUse.OneValue, e => e.separator));
        Add<Split>(ResultRule.None,
                   One<Split>(nameof(Split.stringToSplit), OperandUse.OneValue, e => e.stringToSplit),
                   One<Split>(nameof(Split.separator), OperandUse.OneValue, e => e.separator));
        Add<SplitOnMatches>(ResultRule.None,
                            One<SplitOnMatches>(nameof(SplitOnMatches.stringToSplit), OperandUse.OneValue, e => e.stringToSplit),
                            One<SplitOnMatches>(nameof(SplitOnMatches.separatorPattern), OperandUse.OneValue, e => e.separatorPattern));
        Add<PositionOf>(ResultRule.None,
                        One<PositionOf>(nameof(PositionOf.pattern), OperandUse.OneValue, e => e.pattern),
                        One<PositionOf>(nameof(PositionOf.@string), OperandUse.OneValue, e => e.@string));
        Add<LastPositionOf>(ResultRule.None,
                            One<LastPositionOf>(nameof(LastPositionOf.pattern), OperandUse.OneValue, e => e.pattern),
                            One<LastPositionOf>(nameof(LastPositionOf.@string), OperandUse.OneValue, e => e.@string));
        Add<Substring>(ResultRule.None,
                       One<Substring>(nameof(Substring.stringToSub), OperandUse.OneValue, e => e.stringToSub),
                       One<Substring>(nameof(Substring.startIndex), OperandUse.NullResult, e => e.startIndex),
                       One<Substring>(nameof(Substring.length), OperandUse.NullResult, e => e.length));

        // Dates and times.
        Unary<DateFrom>(ResultRule.None, OperandUse.OneValue);
        Unary<TimeFrom>(ResultRule.None, OperandUse.OneValue);
        Unary<TimezoneFrom>(ResultRule.None, OperandUse.OneValue);
        Unary<TimezoneOffsetFrom>(ResultRule.None, OperandUse.OneValue);
        Unary<DateTimeComponentFrom>(ResultRule.None, OperandUse.OneValue);
        Leaf<Today>();
        Leaf<Now>();
        Leaf<TimeOfDay>();
        Add<Date>(ResultRule.None,
                  One<Date>(nameof(Date.year), OperandUse.NullResult, e => e.year),
                  One<Date>(nameof(Date.month), OperandUse.NullResult, e => e.month),
                  One<Date>(nameof(Date.day), OperandUse.NullResult, e => e.day));
        Add<DateTime>(ResultRule.None,
                      One<DateTime>(nameof(DateTime.year), OperandUse.NullResult, e => e.year),
                      One<DateTime>(nameof(DateTime.month), OperandUse.NullResult, e => e.month),
                      One<DateTime>(nameof(DateTime.day), OperandUse.NullResult, e => e.day),
                      One<DateTime>(nameof(DateTime.hour), OperandUse.NullResult, e => e.hour),
                      One<DateTime>(nameof(DateTime.minute), OperandUse.NullResult, e => e.minute),
                      One<DateTime>(nameof(DateTime.second), OperandUse.NullResult, e => e.second),
                      One<DateTime>(nameof(DateTime.millisecond), OperandUse.NullResult, e => e.millisecond),
                      One<DateTime>(nameof(DateTime.timezoneOffset), OperandUse.NullResult, e => e.timezoneOffset));
        Add<Time>(ResultRule.None,
                  One<Time>(nameof(Time.hour), OperandUse.NullResult, e => e.hour),
                  One<Time>(nameof(Time.minute), OperandUse.NullResult, e => e.minute),
                  One<Time>(nameof(Time.second), OperandUse.NullResult, e => e.second),
                  One<Time>(nameof(Time.millisecond), OperandUse.NullResult, e => e.millisecond));

        // Intervals. Null as a bound means an unknown or an open-ended one.
        Add<Interval>(ResultRule.None,
                      One<Interval>(nameof(Interval.low), OperandUse.NullResult, e => e.low),
                      One<Interval>(nameof(Interval.lowClosedExpression), OperandUse.OneValue, e => e.lowClosedExpression),
                      One<Interval>(nameof(Interval.high), OperandUse.NullResult, e => e.high),
                      One<Interval>(nameof(Interval.highClosedExpression), OperandUse.OneValue, e => e.highClosedExpression));
        Unary<PointFrom>(ResultRule.None, OperandUse.OneValue);
        Unary<Width>(ResultRule.None, OperandUse.OneValue);
        Unary<Size>(ResultRule.None, OperandUse.OneValue);
        Unary<Start>(ResultRule.None, OperandUse.OneValue);
        Unary<End>(ResultRule.None, OperandUse.OneValue);
        Binary<SameAs>(ResultRule.None, OperandUse.OneValue);
        Binary<SameOrBefore>(ResultRule.None, OperandUse.OneValue);
        Binary<SameOrAfter>(ResultRule.None, OperandUse.OneValue);
        Binary<Before>(ResultRule.None, OperandUse.OneValue);
        Binary<After>(ResultRule.None, OperandUse.OneValue);
        Binary<Meets>(ResultRule.None, OperandUse.OneValue);
        Binary<MeetsBefore>(ResultRule.None, OperandUse.OneValue);
        Binary<MeetsAfter>(ResultRule.None, OperandUse.OneValue);
        Binary<Overlaps>(ResultRule.None, OperandUse.OneValue);
        Binary<OverlapsBefore>(ResultRule.None, OperandUse.OneValue);
        Binary<OverlapsAfter>(ResultRule.None, OperandUse.OneValue);
        Binary<Starts>(ResultRule.None, OperandUse.OneValue);
        Binary<Ends>(ResultRule.None, OperandUse.OneValue);
        Binary<Collapse>(ResultRule.None, OperandUse.OneValue);
        Binary<Expand>(ResultRule.None, OperandUse.OneValue);

        // Lists.
        Add<List>(ResultRule.List, Many<List>(nameof(List.element), OperandUse.Keeps, e => e.element));
        Unary<ToList>(ResultRule.List, OperandUse.Keeps);
        Unary<Exists>(ResultRule.None, OperandUse.Keeps);
        Unary<Length>(ResultRule.None, OperandUse.Keeps);
        Unary<Distinct>(ResultRule.Operands, OperandUse.Keeps);
        Unary<Flatten>(ResultRule.Element, OperandUse.Keeps);
        Unary<SingletonFrom>(ResultRule.Element, OperandUse.Keeps);
        Nary<Union>(ResultRule.Operands, OperandUse.Keeps);
        Nary<Intersect>(ResultRule.Operands, OperandUse.Keeps);
        Nary<Except>(ResultRule.Operands, OperandUse.Keeps);
        Add<First>(ResultRule.Element, One<First>(nameof(First.source), OperandUse.Keeps, e => e.source));
        Add<Last>(ResultRule.Element, One<Last>(nameof(Last.source), OperandUse.Keeps, e => e.source));
        Add<Indexer>(ResultRule.Element,
                     One<Indexer>("operand[0]", OperandUse.Keeps, e => e.operand?.ElementAtOrDefault(0)),
                     One<Indexer>("operand[1]", OperandUse.OneValue, e => e.operand?.ElementAtOrDefault(1)));
        Add<IndexOf>(ResultRule.None,
                     One<IndexOf>(nameof(IndexOf.source), OperandUse.Keeps, e => e.source),
                     One<IndexOf>(nameof(IndexOf.element), OperandUse.Keeps, e => e.element));
        Add<Slice>(ResultRule.Operands,
                   One<Slice>(nameof(Slice.source), OperandUse.Keeps, e => e.source),
                   One<Slice>(nameof(Slice.startIndex), OperandUse.NullResult, e => e.startIndex),
                   One<Slice>(nameof(Slice.endIndex), OperandUse.NullResult, e => e.endIndex));

        // Aggregates.
        Aggregate<Count>(ResultRule.None, OperandUse.Keeps);
        Aggregate<AllTrue>(ResultRule.None, OperandUse.Keeps);
        Aggregate<AnyTrue>(ResultRule.None, OperandUse.Keeps);
        Aggregate<Min>(ResultRule.Element, OperandUse.Keeps);
        Aggregate<Max>(ResultRule.Element, OperandUse.Keeps);
        Aggregate<Avg>(ResultRule.None, OperandUse.EveryValue);
        Aggregate<GeometricMean>(ResultRule.None, OperandUse.EveryValue);
        Aggregate<Median>(ResultRule.None, OperandUse.EveryValue);
        Aggregate<Mode>(ResultRule.None, OperandUse.EveryValue);
        Aggregate<Product>(ResultRule.None, OperandUse.EveryValue);
        Aggregate<StdDev>(ResultRule.None, OperandUse.EveryValue);
        Aggregate<PopulationStdDev>(ResultRule.None, OperandUse.EveryValue);
        Aggregate<Variance>(ResultRule.None, OperandUse.EveryValue);
        Aggregate<PopulationVariance>(ResultRule.None, OperandUse.EveryValue);

        // Structured values. An instance is a value of the model or of a System type, which holds single values.
        Add<Tuple>(ResultRule.Structure, Many<Tuple>("element.value", OperandUse.Keeps, e => e.element?.Select(element => element.value)));
        Add<Instance>(ResultRule.None, Many<Instance>("element.value", OperandUse.OneValue, e => e.element?.Select(element => element.value)));
        Add<Property>(ResultRule.Structure, One<Property>(nameof(Property.source), OperandUse.Keeps, e => e.source));

        // Queries.
        Add<Query>(ResultRule.Structure,
                   Many<Query>("source.expression", OperandUse.Keeps, e => e.source?.Select(source => source.expression)),
                   Many<Query>("let.expression", OperandUse.Keeps, e => e.let?.Select(let => let.expression)),
                   Many<Query>("relationship.expression", OperandUse.Keeps, e => e.relationship?.Select(relationship => relationship.expression)),
                   Many<Query>("relationship.suchThat", OperandUse.OneValue, e => e.relationship?.Select(relationship => relationship.suchThat)),
                   One<Query>("where", OperandUse.OneValue, e => e.@where),
                   One<Query>("return.expression", OperandUse.Keeps, e => e.@return?.expression),
                   One<Query>("aggregate.expression", OperandUse.Keeps, e => e.aggregate?.expression),
                   One<Query>("aggregate.starting", OperandUse.Keeps, e => e.aggregate?.starting),
                   Many<Query>("sort.by.expression", OperandUse.Keeps, e => e.sort?.by?.OfType<ByExpression>().Select(by => by.expression)));

        // References. A parameter's value comes from outside the library, so it is one value.
        Add<ExpressionRef>(ResultRule.Structure);
        Add<FunctionRef>(ResultRule.Structure, Many<FunctionRef>(nameof(FunctionRef.operand), OperandUse.Keeps, e => e.operand));
        Add<OperandRef>(ResultRule.Structure);
        Add<AliasRef>(ResultRule.Structure);
        Add<QueryLetRef>(ResultRule.Structure);
        Add<IdentifierRef>(ResultRule.Structure);
        Leaf<ParameterRef>();
        Leaf<CodeRef>();
        Leaf<CodeSystemRef>();
        Leaf<ConceptRef>();
        Leaf<ValueSetRef>();

        // Literals and constants.
        Leaf<Literal>();
        Leaf<Null>();
        Leaf<Quantity>();
        Add<Ratio>(ResultRule.None,
                   One<Ratio>(nameof(Ratio.numerator), OperandUse.OneValue, e => e.numerator),
                   One<Ratio>(nameof(Ratio.denominator), OperandUse.OneValue, e => e.denominator));
        Leaf<MinValue>();
        Leaf<MaxValue>();
        Add<Code>(ResultRule.None, One<Code>(nameof(Code.system), OperandUse.OneValue, e => e.system));
        Add<Concept>(ResultRule.None, Many<Concept>(nameof(Concept.code), OperandUse.OneValue, e => e.code));

        // Terminology and retrieves.
        Add<InCodeSystem>(ResultRule.None,
                          One<InCodeSystem>(nameof(InCodeSystem.code), OperandUse.OneValue, e => e.code),
                          One<InCodeSystem>(nameof(InCodeSystem.codesystem), OperandUse.OneValue, e => e.codesystem),
                          One<InCodeSystem>(nameof(InCodeSystem.codesystemExpression), OperandUse.OneValue, e => e.codesystemExpression));
        Add<AnyInCodeSystem>(ResultRule.None,
                             One<AnyInCodeSystem>(nameof(AnyInCodeSystem.codes), OperandUse.OneValue, e => e.codes),
                             One<AnyInCodeSystem>(nameof(AnyInCodeSystem.codesystem), OperandUse.OneValue, e => e.codesystem),
                             One<AnyInCodeSystem>(nameof(AnyInCodeSystem.codesystemExpression), OperandUse.OneValue, e => e.codesystemExpression));
        Add<InValueSet>(ResultRule.None,
                        One<InValueSet>(nameof(InValueSet.code), OperandUse.OneValue, e => e.code),
                        One<InValueSet>(nameof(InValueSet.valueset), OperandUse.OneValue, e => e.valueset),
                        One<InValueSet>(nameof(InValueSet.valuesetExpression), OperandUse.OneValue, e => e.valuesetExpression));
        Add<AnyInValueSet>(ResultRule.None,
                           One<AnyInValueSet>(nameof(AnyInValueSet.codes), OperandUse.OneValue, e => e.codes),
                           One<AnyInValueSet>(nameof(AnyInValueSet.valueset), OperandUse.OneValue, e => e.valueset),
                           One<AnyInValueSet>(nameof(AnyInValueSet.valuesetExpression), OperandUse.OneValue, e => e.valuesetExpression));
        Unary<ExpandValueSet>(ResultRule.None, OperandUse.OneValue);
        Binary<Subsumes>(ResultRule.None, OperandUse.OneValue);
        Binary<SubsumedBy>(ResultRule.None, OperandUse.OneValue);
        Add<Retrieve>(ResultRule.None,
                      One<Retrieve>(nameof(Retrieve.id), OperandUse.OneValue, e => e.id),
                      One<Retrieve>(nameof(Retrieve.codes), OperandUse.OneValue, e => e.codes),
                      One<Retrieve>(nameof(Retrieve.dateRange), OperandUse.OneValue, e => e.dateRange),
                      One<Retrieve>(nameof(Retrieve.context), OperandUse.OneValue, e => e.context),
                      Many<Retrieve>("codeFilter.value", OperandUse.OneValue, e => e.codeFilter?.Select(filter => filter.value)),
                      Many<Retrieve>("dateFilter.value", OperandUse.OneValue, e => e.dateFilter?.Select(filter => filter.value)),
                      Many<Retrieve>("otherFilter.value", OperandUse.OneValue, e => e.otherFilter?.Select(filter => filter.value)));

        // Messages.
        Add<Message>(ResultRule.Operands,
                     One<Message>(nameof(Message.source), OperandUse.Keeps, e => e.source),
                     One<Message>(nameof(Message.condition), OperandUse.OneValue, e => e.condition),
                     One<Message>(nameof(Message.code), OperandUse.OneValue, e => e.code),
                     One<Message>(nameof(Message.severity), OperandUse.OneValue, e => e.severity),
                     One<Message>(nameof(Message.message), OperandUse.OneValue, e => e.message));

        Add<Children>(ResultRule.None, One<Children>(nameof(Children.source), OperandUse.OneValue, e => e.source));
        Add<Descendents>(ResultRule.None, One<Descendents>(nameof(Descendents.source), OperandUse.OneValue, e => e.source));

        // Operators that the compiler does not translate.
        Binary<Times>(ResultRule.NotTranslated, OperandUse.OneValue);
        Add<Search>(ResultRule.NotTranslated, One<Search>(nameof(Search.source), OperandUse.OneValue, e => e.source));
        Add<Filter>(ResultRule.NotTranslated,
                    One<Filter>(nameof(Filter.source), OperandUse.OneValue, e => e.source),
                    One<Filter>(nameof(Filter.condition), OperandUse.OneValue, e => e.condition));
        Add<Sort>(ResultRule.NotTranslated,
                  One<Sort>(nameof(Sort.source), OperandUse.OneValue, e => e.source),
                  Many<Sort>("by.expression", OperandUse.OneValue, e => e.by?.OfType<ByExpression>().Select(by => by.expression)));
        Add<ForEach>(ResultRule.NotTranslated,
                     One<ForEach>(nameof(ForEach.source), OperandUse.OneValue, e => e.source),
                     One<ForEach>(nameof(ForEach.element), OperandUse.OneValue, e => e.element));
        Add<Repeat>(ResultRule.NotTranslated,
                    One<Repeat>(nameof(Repeat.source), OperandUse.OneValue, e => e.source),
                    One<Repeat>(nameof(Repeat.element), OperandUse.OneValue, e => e.element));
        Add<Aggregate>(ResultRule.NotTranslated,
                       One<Aggregate>(nameof(Elm.Aggregate.source), OperandUse.OneValue, e => e.source),
                       One<Aggregate>(nameof(Elm.Aggregate.iteration), OperandUse.OneValue, e => e.iteration),
                       One<Aggregate>(nameof(Elm.Aggregate.initialValue), OperandUse.OneValue, e => e.initialValue));
        Add<Current>(ResultRule.NotTranslated);
        Add<Iteration>(ResultRule.NotTranslated);
        Add<Total>(ResultRule.NotTranslated);
    }

    private static void Leaf<T>() where T : Expression =>
        Add<T>(ResultRule.None);

    private static void Unary<T>(ResultRule result, OperandUse use) where T : UnaryExpression =>
        Add<T>(result, One<T>("operand", use, e => e.operand));

    private static void Binary<T>(ResultRule result, OperandUse use) where T : BinaryExpression =>
        Add<T>(result, Many<T>("operand", use, e => e.operand));

    private static void Nary<T>(ResultRule result, OperandUse use) where T : NaryExpression =>
        Add<T>(result, Many<T>("operand", use, e => e.operand));

    private static void Aggregate<T>(ResultRule result, OperandUse use) where T : AggregateExpression =>
        Add<T>(result, One<T>("source", use, e => e.source));

    /// <summary>Without a precision a boundary has the greatest one, which is what null means for it.</summary>
    private static void Boundary<T>() where T : BinaryExpression =>
        Add<T>(ResultRule.None,
               One<T>("operand[0]", OperandUse.OneValue, e => e.operand?.ElementAtOrDefault(0)),
               One<T>("operand[1]", OperandUse.NullResult, e => e.operand?.ElementAtOrDefault(1)));

    private static void Add<T>(ResultRule result, params OperandRule[] operands) where T : Expression =>
        Rules.Add(typeof(T), new OperatorRule(result, operands));

    private static OperandRule One<T>(string path, OperandUse use, Func<T, Expression?> read) where T : Expression =>
        new(path, use, e => [read((T)e)]);

    private static OperandRule Many<T>(string path, OperandUse use, Func<T, IEnumerable<Expression?>?> read) where T : Expression =>
        new(path, use, e => read((T)e) ?? []);
}
