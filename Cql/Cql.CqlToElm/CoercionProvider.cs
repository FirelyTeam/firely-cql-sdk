/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// Implements type conversion according to the rules defined by the specification. 
    /// </summary>
    /// <seealso href="https://cql.hl7.org/03-developersguide.html#conversion-precedence"/>
    internal class CoercionProvider
    {
        /// <param name="modelProvider">The provider of the models and the conversions they declare.</param>
        /// <param name="options">The options of the translator.</param>
        /// <param name="usesModel">Whether the library being translated has a <c>using</c> for the model of the given
        /// name: only the conversions such a model declares are available. All are when it is <see langword="null"/>.</param>
        public CoercionProvider(IModelProvider modelProvider, IOptions<CqlToElmOptions> options, Func<string, bool>? usesModel = null)
        {
            ModelProvider = modelProvider;
            Options = options.Value;
            UsesModel = usesModel;
        }

        private CoercionProvider(IModelProvider modelProvider, CqlToElmOptions options)
        {
            ModelProvider = modelProvider;
            Options = options;
        }

        private IModelProvider ModelProvider { get; }
        private CqlToElmOptions Options { get; }
        private Func<string, bool>? UsesModel { get; }


        public CoercionResult<Expression> Coerce(Expression expression, TypeSpecifier to)
        {
            // Checking the cost also determines the kind of conversion, if any, we can do.
            var cost = GetCoercionCost(expression.resultTypeSpecifier, to);
            // Next we apply the conversion.  
            if (cost != CoercionCost.Incompatible)
            {
                CoercionResult<Expression> coerced = (expression.resultTypeSpecifier, to, cost) switch
                {
                    (IntervalTypeSpecifier fi, IntervalTypeSpecifier ti, not CoercionCost.ExactMatch) =>
                        new(ChangeIntervalType(expression, fi, ti), cost),
                    (ListTypeSpecifier fl, ListTypeSpecifier tl, not CoercionCost.ExactMatch) =>
                        new(ChangeListType(expression, fl, tl), cost),
                    // A choice converts to any other type through the alternatives that convert to it.
                    (ChoiceTypeSpecifier choice, not ChoiceTypeSpecifier, CoercionCost.ImplicitToSimpleType or CoercionCost.ImplicitToClassType) =>
                        new(ConvertAlternatives(expression, choice, to), cost),
                    // A value converts to a choice by converting to the alternative it converts to, which is then
                    // cast to the choice, so that the argument has the type of the operand.
                    (var from and not ChoiceTypeSpecifier, ChoiceTypeSpecifier, CoercionCost.ImplicitToSimpleType or CoercionCost.ImplicitToClassType) =>
                        new(As(Coerce(expression, ImplicitConversionAlternative(from, to)!).Result, to), cost),
                    (_, _, _) => cost switch
                    {
                        CoercionCost.ExactMatch => new(expression, cost),
                        // Usually, it is a non-strict As, which has the effect of retyping the expression.
                        CoercionCost.Subtype => new(As(expression, to), cost),
                        CoercionCost.MoreCompatible => new(As(expression, to), cost),
                        CoercionCost.LessCompatible => new(As(expression, to), cost),
                        CoercionCost.Cast => new(As(expression, to), cost),
                        CoercionCost.ImplicitToSimpleType => new(ImplicitCastToSimple(expression, to), cost),
                        CoercionCost.ImplicitToClassType => new(ImplicitCastToClass(expression, to), cost),
                        // For promotions and demotions, it involves constructing other expressions.
                        CoercionCost.IntervalPromotion when to is IntervalTypeSpecifier toInterval => new(ToInterval(expression, toInterval), cost),
                        CoercionCost.ListDemotion => new(FromList(expression, to), cost),
                        CoercionCost.IntervalDemotion => new(FromInterval(expression, to), cost),
                        CoercionCost.ListPromotion when to is ListTypeSpecifier toList => new(ToList(expression, toList), cost),
                        // For incompatible conversions, the expression remains unchanged.
                        _ => throw new InvalidOperationException($"Unexpected cost: {Enum.GetName(cost)}")
                    }
                };
                return coerced with { Score = GetCoercionScore(expression.resultTypeSpecifier, to, cost) };
            }
            else
                return new(expression, cost);


            // These are the conversions.
            Expression As(Expression expression, TypeSpecifier type)
            {
                if (expression.resultTypeSpecifier == type)
                    return expression;
                else return new As
                {
                    operand = expression,
                    asTypeSpecifier = type,
                    asType = type is NamedTypeSpecifier nts ? nts.name : null,
                    locator = expression.locator,
                }.WithResultType(type);
            }

            Expression ImplicitCastToSimple(Expression expression, TypeSpecifier to)
            {
                var fr = FunctionRefForModelConversion(expression.resultTypeSpecifier, to);
                if (fr is not null)
                {
                    fr.operand = new[] { expression };
                    fr.WithResultType(to);
                    return fr;
                }
                Expression convert;
                if (to == SystemTypes.BooleanType)
                    convert = new ToBoolean { operand = expression };
                else if (to == SystemTypes.IntegerType)
                    convert = new ToInteger { operand = expression };
                else if (to == SystemTypes.LongType)
                    convert = new ToLong { operand = expression };
                else if (to == SystemTypes.DecimalType)
                    convert = new ToDecimal { operand = expression };
                else if (to == SystemTypes.StringType)
                    convert = new ToString { operand = expression };
                else if (to == SystemTypes.DateTimeType)
                    convert = new ToDateTime { operand = expression };
                else if (to == SystemTypes.DateType)
                    convert = new ToDate { operand = expression };
                else if (to == SystemTypes.TimeType)
                    convert = new ToTime { operand = expression };
                else
                {
                    convert = new As
                    {
                        operand = expression,
                        asTypeSpecifier = to,
                        asType = to is NamedTypeSpecifier nts ? nts.name : null
                    };
                }
                return convert
                    .WithLocator(expression.locator)
                    .WithResultType(to);
            }

            Expression ImplicitCastToClass(Expression expression, TypeSpecifier to)
            {
                var fr = FunctionRefForModelConversion(expression.resultTypeSpecifier, to);
                if (fr is not null)
                {
                    fr.operand = new[] { expression };
                    fr.WithResultType(to);
                    return fr;
                }
                Expression convert;
                if (to == SystemTypes.QuantityType)
                    convert = new ToQuantity { operand = expression };
                else if (to == SystemTypes.DateType)
                    convert = new ToDate { operand = expression };
                else if (to == SystemTypes.DateTimeType)
                    convert = new ToDateTime { operand = expression };
                else if (to == SystemTypes.TimeType)
                    convert = new ToTime { operand = expression };
                else if (to == SystemTypes.ConceptType)
                    convert = new ToConcept { operand = expression };
                else if (to == SystemTypes.RatioType)
                    convert = new ToRatio { operand = expression };
                // valueset to list<code>; https://cql.hl7.org/04-logicalspecification.html#expandvalueset
                else if (expression.resultTypeSpecifier == SystemTypes.ValueSetType && to == SystemTypes.CodeType.ToListType())
                    convert = new ExpandValueSet { operand = expression }.WithResultType(SystemTypes.CodeType.ToListType());
                else
                {
                    convert = new As
                    {
                        operand = expression,
                        asTypeSpecifier = to,
                        asType = to is NamedTypeSpecifier nts ? nts.name : null
                    };
                }
                return convert
                    .WithLocator(expression.locator)
                    .WithResultType(to);
            }

            // A choice converts through the alternatives that convert to the type, as the reference translator converts
            // it: the only one is cast and converted; of several, a Case converts the one the value has at run time, and
            // gives null for a value of any other alternative. The expression is repeated for each of them.
            Expression ConvertAlternatives(Expression expression, ChoiceTypeSpecifier choice, TypeSpecifier to)
            {
                var alternatives = ElmFactory.FlattenChoice(choice)
                    .Distinct()
                    .Where(alternative => HasImplicitConversion(alternative, to))
                    .ToArray();
                if (alternatives is [var only])
                    return Convert(only);
                return new Case
                {
                    caseItem = alternatives
                        .Select(alternative => new CaseItem
                        {
                            when = IsOfType(expression, alternative),
                            then = Convert(alternative),
                            locator = expression.locator,
                        }.WithResultType(to))
                        .ToArray(),
                    @else = new Null().WithResultType(to),
                    locator = expression.locator,
                }.WithResultType(to);

                Expression Convert(TypeSpecifier alternative) => Coerce(As(expression, alternative), to).Result;
            }

            Interval ToInterval(Expression expression, IntervalTypeSpecifier type) =>
                new Interval { low = ConvertElement(expression, type.pointType), high = ConvertElement(expression, type.pointType), highClosed = true, lowClosed = true }.WithResultType(type);

            Expression FromList(Expression list, TypeSpecifier to) =>
                Demoted(new SingletonFrom { operand = list }, ((ListTypeSpecifier)list.resultTypeSpecifier).elementType, to);

            Expression FromInterval(Expression interval, TypeSpecifier to) =>
                Demoted(new Start { operand = interval }, ((IntervalTypeSpecifier)interval.resultTypeSpecifier).pointType, to);

            Expression ToList(Expression expression, ListTypeSpecifier to) =>
                new ToList { operand = ConvertElement(expression, to.elementType) }.WithResultType(to);

            // The element or point of a promotion or demotion is converted when it needs an implicit conversion or a
            // further promotion or demotion. Otherwise a promoted element is cast with As, and so is a demoted one that
            // needs a cast, such as a choice to one of its alternatives; any other demoted one is only retyped. A cast
            // element still counts towards the score (see NestedScore).
            bool NeedsConversion(TypeSpecifier from, TypeSpecifier to) =>
                GetCoercionCost(from, to) is > CoercionCost.Cast and not CoercionCost.Incompatible;

            Expression ConvertElement(Expression element, TypeSpecifier to) =>
                NeedsConversion(element.resultTypeSpecifier, to) ? Coerce(element, to).Result : As(element, to);

            Expression Demoted(Expression demotion, TypeSpecifier elementType, TypeSpecifier to) =>
                IsElementConversion(GetCoercionCost(elementType, to))
                    ? Coerce(demotion.WithResultType(elementType), to).Result
                    : As(demotion.WithResultType(to), to);

            // T to List<U> => list promotion
            // List<T> to U => list demotion
            // List<T> to List<U> => select with coerce
            Expression ChangeListType(Expression expression, ListTypeSpecifier fromList, ListTypeSpecifier toList) =>
                SingleSourceQuery(expression, "X", fromList.elementType, aliasRef => Coerce(aliasRef, toList.elementType).Result, toList);

            // A query with the expression as its only source, under the given alias, that returns what the body builds
            // from a reference to that alias, which has the given type: an element of the expression when it is a
            // list, the expression itself otherwise.
            Query SingleSourceQuery(Expression expression, string alias, TypeSpecifier aliasType, Func<AliasRef, Expression> body, TypeSpecifier resultType)
            {
                var source = new AliasedQuerySource
                {
                    alias = alias,
                    expression = expression,
                }.WithResultType(expression.resultTypeSpecifier);
                var aliasRef = new AliasRef
                {
                    name = source.alias,
                }.WithResultType(aliasType);
                return new Query
                {
                    source = [source],
                    @return = new ReturnClause
                    {
                        distinct = false,
                        expression = body(aliasRef),
                    }
                }.WithResultType(resultType);
            }

            Expression ChangeIntervalType(Expression expression, IntervalTypeSpecifier fromInterval, IntervalTypeSpecifier toInterval)
            {
                // An interval selector converts each of its boundaries in place, as the reference translator does, so
                // that each boundary is still evaluated once. Its closedness carries over unchanged, and so do its
                // annotations, which hold the errors reported on it.
                if (expression is Elm.Interval selector)
                    return new Elm.Interval
                    {
                        annotation = selector.annotation,
                        localId = selector.localId,
                        low = convertBoundary(selector.low),
                        lowClosed = selector.lowClosed,
                        lowClosedExpression = selector.lowClosedExpression,
                        high = convertBoundary(selector.high),
                        highClosed = selector.highClosed,
                        highClosedExpression = selector.highClosedExpression,
                        locator = selector.locator,
                    }.WithResultType(toInterval);

                // Any other interval is read through its boundary properties, as the reference translator does. It is
                // bound once, as the single source of a query, so that it is evaluated once however often it is read.
                // Its alias differs from the list conversion's, so that the query does not redefine the alias of a
                // list conversion it is nested in, which a code builder may refuse. The compiler compares aliases
                // without the leading '$', so it still clashes with an enclosing alias or let named interval. Its
                // return reads only that alias, so it is never nested in another interval binding.
                return SingleSourceQuery(expression, "$interval", fromInterval, readBoundaries, toInterval);

                Expression readBoundaries(AliasRef aliasRef)
                {
                    var low = new Property { source = aliasRef, path = "low" }.WithResultType(fromInterval.pointType);
                    var lowClosed = new Property { source = aliasRef, path = "lowClosed" }.WithResultType(SystemTypes.BooleanType);
                    var high = new Property { source = aliasRef, path = "high" }.WithResultType(fromInterval.pointType);
                    var highClosed = new Property { source = aliasRef, path = "highClosed" }.WithResultType(SystemTypes.BooleanType);
                    var interval = new Elm.Interval
                    {
                        low = convertBoundary(low),
                        high = convertBoundary(high),
                        lowClosedExpression = lowClosed,
                        highClosedExpression = highClosed
                    }.WithResultType(toInterval);
                    // Such an interval may be null, and the converted interval is then null too, not an interval with
                    // null boundaries.
                    return new If
                    {
                        condition = new IsNull { operand = aliasRef }.WithResultType(SystemTypes.BooleanType),
                        then = As(new Null().WithResultType(SystemTypes.AnyType), toInterval),
                        @else = interval,
                    }.WithResultType(toInterval);
                }

                Expression? convertBoundary(Expression? boundary) =>
                    boundary is null ? null : Coerce(boundary, toInterval.pointType).Result;
            }
        }




        /// <summary>
        /// Computes the cost of conversion according to the specification's conversion precendence rules.
        /// </summary>
        /// <seealso href="https://cql.hl7.org/03-developersguide.html#conversion-precedence"/>
        public CoercionCost GetCoercionCost(TypeSpecifier from, TypeSpecifier to)
        {
            if (IsExactMatch(from, to))
                return CoercionCost.ExactMatch;
            else if (from is ListTypeSpecifier fromList && to is ListTypeSpecifier toList)
                return GetCoercionCost(fromList.elementType, toList.elementType);
            else if (from is IntervalTypeSpecifier fromInterval && to is IntervalTypeSpecifier toInterval)
                return GetCoercionCost(fromInterval.pointType, toInterval.pointType);
            // Do not coerce to an invalid interval type - comes before subtype because every interval type
            // is a subtype of Interval<Any>, which is not a valid interval type.
            else if (to is IntervalTypeSpecifier toInterval_ && !IsValidIntervalType(toInterval_))
                return CoercionCost.Incompatible;
            else if (IsSubtype(from, to))
                return CoercionCost.Subtype;
            else if (IsCompatible(from, to))
                return to switch
                {
                    ListTypeSpecifier => CoercionCost.LessCompatible,
                    IntervalTypeSpecifier => CoercionCost.LessCompatible,
                    _ => CoercionCost.MoreCompatible,
                };
            else if (CanBeCast(from, to))
                return CoercionCost.Cast;
            else if (ImplicitConversionAlternative(from, to) is { } alternative)
                return GetCoercionCost(from, alternative);
            else if (HasImplicitConversion(from, to))
            {
                if (IsSimpleType(to))
                    return CoercionCost.ImplicitToSimpleType;
                else if (IsClassType(to))
                    return CoercionCost.ImplicitToClassType;
                else return CoercionCost.Incompatible;
            }
            else if ((Options.EnableIntervalPromotion ?? false)
                && to is IntervalTypeSpecifier promotableInterval
                && from is not IntervalTypeSpecifier
                && CanBePromoted(from, promotableInterval))
                return CoercionCost.IntervalPromotion;
            else if (!(Options.DisableListDemotion ?? false)
                && from is ListTypeSpecifier listType && CanBeDemoted(listType, to))
                return CoercionCost.ListDemotion;
            else if ((Options.EnableIntervalDemotion ?? false)
                && from is IntervalTypeSpecifier demotableInterval
                && to is not IntervalTypeSpecifier
                && CanBeDemoted(demotableInterval, to))
                return CoercionCost.IntervalDemotion;
            else if (!(Options.DisableListPromotion ?? false)
                && to is ListTypeSpecifier promotableListType && CanBePromoted(from, promotableListType))
                return CoercionCost.ListPromotion;
            else
                return CoercionCost.Incompatible;
        }

        /// <summary>
        /// Ranks the conversion from <paramref name="from"/> to <paramref name="to"/>, whose
        /// <see cref="GetCoercionCost(TypeSpecifier, TypeSpecifier)">cost</see> is <paramref name="cost"/>, among others:
        /// the cost, plus, for a list or interval promotion or demotion, the score of the conversion its element or point
        /// needs, as the reference translator adds the score of the element conversion to that of a promotion or demotion.
        /// So <c>Integer</c> promotes to <c>List&lt;Integer&gt;</c> at a lower score than to <c>List&lt;Decimal&gt;</c>,
        /// which needs <c>ToDecimal</c> on the element. An element that is an exact match, a subtype or compatible needs no
        /// conversion and adds nothing.
        /// </summary>
        /// <seealso href="https://cql.hl7.org/03-developersguide.html#conversion-precedence"/>
        private int GetCoercionScore(TypeSpecifier from, TypeSpecifier to, CoercionCost cost) =>
            (cost, from, to) switch
            {
                (CoercionCost.ExactMatch or CoercionCost.Incompatible, _, _) => (int)cost,
                // GetCoercionCost takes the cost of a list or interval conversion from its element or point type.
                (_, ListTypeSpecifier fromList, ListTypeSpecifier toList) => GetCoercionScore(fromList.elementType, toList.elementType, cost),
                (_, IntervalTypeSpecifier fromInterval, IntervalTypeSpecifier toInterval) => GetCoercionScore(fromInterval.pointType, toInterval.pointType, cost),
                (CoercionCost.ListPromotion, _, ListTypeSpecifier toList) => (int)cost + NestedScore(from, toList.elementType),
                (CoercionCost.IntervalPromotion, _, IntervalTypeSpecifier toInterval) => (int)cost + NestedScore(from, toInterval.pointType),
                (CoercionCost.ListDemotion, ListTypeSpecifier fromList, _) => (int)cost + NestedScore(fromList.elementType, to),
                (CoercionCost.IntervalDemotion, IntervalTypeSpecifier fromInterval, _) => (int)cost + NestedScore(fromInterval.pointType, to),
                // A conversion to an alternative of a choice is followed by a widening cast to the choice, which the
                // reference translator scores as a cast on top of the conversion. An implicit conversion to a choice
                // is always one to an alternative of it. The costs here start one higher than the reference
                // translator's from a cast on, so the sum is lowered by one to keep it below a list promotion.
                (CoercionCost.ImplicitToSimpleType or CoercionCost.ImplicitToClassType, not ChoiceTypeSpecifier, ChoiceTypeSpecifier) =>
                    (int)CoercionCost.Cast + (int)cost - 1,
                _ => (int)cost,
            };

        /// <summary>
        /// The alternative of the choice <paramref name="to"/> that a value of <paramref name="from"/>, which is not a
        /// choice, converts to implicitly, <c>Date</c> to <c>DateTime</c> or <c>Interval&lt;Date&gt;</c> to
        /// <c>Interval&lt;DateTime&gt;</c>: the first one that it converts to, as the reference translator converts a
        /// value to a choice. It is <see langword="null"/> when <paramref name="to"/> is not a choice or
        /// <paramref name="from"/> is, or when no alternative has such a conversion.
        /// </summary>
        private TypeSpecifier? ImplicitConversionAlternative(TypeSpecifier from, TypeSpecifier to) =>
            from is not ChoiceTypeSpecifier && to is ChoiceTypeSpecifier choice
                ? ElmFactory.FlattenChoice(choice).FirstOrDefault(alternative =>
                    GetCoercionCost(from, alternative) is CoercionCost.ImplicitToSimpleType or CoercionCost.ImplicitToClassType)
                : null;

        // The score of the conversion an element or point needs; nothing when it needs none.
        private int NestedScore(TypeSpecifier from, TypeSpecifier to) =>
            GetCoercionCost(from, to) is var cost && IsElementConversion(cost)
                ? GetCoercionScore(from, to, cost)
                : 0;

        // Whether an element or point at this cost needs a conversion: anything beyond an exact match, a subtype or
        // compatible, which only retype it.
        private static bool IsElementConversion(CoercionCost cost) =>
            cost is > CoercionCost.LessCompatible and not CoercionCost.Incompatible;

        /// <summary>
        /// Finds the type that values of both <paramref name="first"/> and <paramref name="second"/> can be
        /// coerced to without a run-time type test, as the reference translator does for the branches of a
        /// conditional: the other type when one is <c>Any</c>; the wider type when one is a subtype of the
        /// other, or an alternative of it; the target of an implicit conversion between the two (including
        /// list and interval conversions through their element and point types, and the promotions and
        /// demotions the options allow); and otherwise a choice of both, flattened.
        /// </summary>
        /// <remarks>
        /// No conversion is attempted when either type is a choice, since converting a choice to one of
        /// its alternatives discards the others, and none between two tuple types, which the reference
        /// translator also leaves as a choice.
        /// </remarks>
        internal TypeSpecifier FindCompatibleType(TypeSpecifier first, TypeSpecifier second)
        {
            if (first == SystemTypes.AnyType)
                return second;
            if (second == SystemTypes.AnyType)
                return first;
            if (Covers(first, second))
                return first;
            if (Covers(second, first))
                return second;
            if (first is not ChoiceTypeSpecifier && second is not ChoiceTypeSpecifier
                && !(first is TupleTypeSpecifier && second is TupleTypeSpecifier))
            {
                if (IsImplicitlyConvertible(second, first))
                    return first;
                if (IsImplicitlyConvertible(first, second))
                    return second;
            }
            return ElmFactory.ChoiceOf(first, second);
        }

        /// <summary>
        /// The element type that both operands of a list <c>union</c>, <c>intersect</c> or <c>except</c> are cast to
        /// when the element types of <paramref name="left"/> and <paramref name="right"/> differ: the choice of the
        /// alternatives of both, flattened and without duplicates, as the reference translator casts them. It is
        /// <see langword="null"/> when an operand is not a list, or when the operands need no common choice: one element
        /// type is <c>Any</c> or a subtype of the other, or one converts implicitly to the other, or the choice is left
        /// with a single alternative. Where one converts implicitly to the other, the reference translator forms the
        /// choice instead.
        /// </summary>
        /// <remarks>
        /// As in <see cref="FindCompatibleType(TypeSpecifier, TypeSpecifier)"/>, no conversion is considered when either
        /// element type is a choice, or between two tuple types. A choice is not a subtype of another choice, nor a type a
        /// subtype of a choice that includes it, so a list of a choice and a list of one of its alternatives are both cast
        /// too, as the reference translator casts them.
        /// </remarks>
        /// <seealso href="https://cql.hl7.org/03-developersguide.html#choice-types"/>
        internal ChoiceTypeSpecifier? FindSetOperandChoice(TypeSpecifier left, TypeSpecifier right)
        {
            if (left is not ListTypeSpecifier { elementType: { } first } || right is not ListTypeSpecifier { elementType: { } second })
                return null;
            if (first == SystemTypes.AnyType || second == SystemTypes.AnyType || IsSubtype(first, second) || IsSubtype(second, first))
                return null;
            if (first is not ChoiceTypeSpecifier && second is not ChoiceTypeSpecifier
                && !(first is TupleTypeSpecifier && second is TupleTypeSpecifier)
                && (IsImplicitlyConvertible(first, second) || IsImplicitlyConvertible(second, first)))
                return null;
            var choice = ElmFactory.ChoiceOf(first, second);
            return choice.choice.Length > 1 ? choice : null;
        }

        /// <summary>
        /// The element type of the result of an <c>intersect</c> of lists of <paramref name="left"/> and
        /// <paramref name="right"/>: the alternatives both have, as one type; or <see langword="null"/> when the result
        /// keeps the choice of all of them. It keeps the choice when the two have no alternative in common, and when an
        /// alternative of one may hold a value equal to one of a different alternative of the other: one is a subtype of
        /// the other or converts implicitly to it, such as <c>Integer</c> and <c>Decimal</c>, or both are written as the
        /// same type, such as two profiles of one FHIR resource, or both are lists whose element types have such
        /// alternatives or one in common. Two lists whose element types have neither, such as a list of
        /// <c>Integer</c> and a list of <c>String</c>, are never equal.
        /// </summary>
        /// <param name="left">The element type of the left operand.</param>
        /// <param name="right">The element type of the right operand.</param>
        /// <param name="noValuesInCommon">Set to <see langword="true"/> when the two have no alternative in common and
        /// none may hold a value equal to one of the other: an <c>intersect</c> of such lists holds at most a null
        /// element, and an <c>except</c> removes nothing but null elements.</param>
        /// <seealso href="https://cql.hl7.org/03-developersguide.html#choice-types"/>
        internal TypeSpecifier? FindIntersectElementType(TypeSpecifier left, TypeSpecifier right, out bool noValuesInCommon)
        {
            var leftAlternatives = ElmFactory.FlattenChoice(left).Distinct().ToArray();
            var rightAlternatives = ElmFactory.FlattenChoice(right).Distinct().ToArray();
            TargetTypeMapper? mapper = null;
            noValuesInCommon = false;
            if (leftAlternatives.Any(l => rightAlternatives.Any(r => mayShareValues(l, r))))
                return null;
            var common = leftAlternatives.Intersect(rightAlternatives).ToArray();
            noValuesInCommon = common.Length == 0;
            return common switch
            {
                [] => null,
                [var single] => single,
                _ => new ChoiceTypeSpecifier(common),
            };

            bool mayShareValues(TypeSpecifier l, TypeSpecifier r)
            {
                if (l == r)
                    return false;
                if (IsSubtype(l, r) || IsSubtype(r, l) || IsImplicitlyConvertible(l, r) || IsImplicitlyConvertible(r, l))
                    return true;
                // Two lists hold equal values when their elements may be equal: an alternative of one element type is,
                // or may hold a value equal to, an alternative of the other, as with a choice that includes the other.
                if (l is ListTypeSpecifier { elementType: { } le } && r is ListTypeSpecifier { elementType: { } re })
                {
                    var leftElements = ElmFactory.FlattenChoice(le).Distinct().ToArray();
                    var rightElements = ElmFactory.FlattenChoice(re).Distinct().ToArray();
                    return leftElements.Any(a => rightElements.Any(b => a == b || mayShareValues(a, b)));
                }
                mapper ??= new TargetTypeMapper(ModelProvider);
                return mapper.MapCopy(l) == mapper.MapCopy(r);
            }
        }

        /// <summary>
        /// Folds <see cref="FindCompatibleType(TypeSpecifier, TypeSpecifier)"/> over <paramref name="types"/>;
        /// <c>Any</c> when there are none.
        /// </summary>
        internal TypeSpecifier FindCompatibleType(IEnumerable<TypeSpecifier> types) =>
            types.Aggregate((TypeSpecifier)SystemTypes.AnyType, FindCompatibleType);

        /// <summary>
        /// Whether a value of <paramref name="other"/> is already a value of <paramref name="type"/>: a
        /// subtype of it, or of one of its alternatives when it is a choice.
        /// </summary>
        private bool Covers(TypeSpecifier type, TypeSpecifier other) =>
            IsSubtype(other, type)
            || (type is ChoiceTypeSpecifier choice && ElmFactory.FlattenChoice(choice).Any(alternative => IsSubtype(other, alternative)));

        /// <summary>
        /// Whether <paramref name="from"/> converts to <paramref name="to"/> by an implicit conversion, promotion
        /// or demotion; a cast is a run-time type test, not a conversion.
        /// </summary>
        private bool IsImplicitlyConvertible(TypeSpecifier from, TypeSpecifier to) =>
            GetCoercionCost(from, to) is not (CoercionCost.Incompatible or CoercionCost.Cast);

        // All types exactly match Any
        internal bool IsExactMatch(TypeSpecifier from, TypeSpecifier to) =>
            from == to;

        internal bool IsSubtype(TypeSpecifier from, TypeSpecifier to) =>
            from.IsSubtypeOf(to, ModelProvider);

        // The spec language is:
        // If the invocation type is compatible with the declared type of the argument (e.g., the invocation type is Any)
        // Update: per Bryn, this conversion is specifically to allow the null keyword to be passed to functions without casting.
        internal bool IsCompatible(TypeSpecifier from, TypeSpecifier to) =>
            from == SystemTypes.AnyType;

        internal bool CanBeCast(TypeSpecifier from, TypeSpecifier to)
        {
            // Casting is the operation of treating a value of some base type as a more specific type at run-time. 
            if (IsSubtype(to, from))
                return true;
            else if (from is ChoiceTypeSpecifier fromChoice)
            {
                if (to is ChoiceTypeSpecifier toChoice)
                    return fromChoice.choice?.Any(ft => toChoice.choice?.Any(tt => CanBeCast(ft, tt)) ?? false) ?? false;
                else
                    return fromChoice.choice?.Any(ft => CanBeCast(ft, to)) ?? false;
            }
            else if (to is ChoiceTypeSpecifier toChoice)
            {
                return toChoice.choice?.Any(tt => CanBeCast(from, tt)) ?? false;
            }
            else if (from is ListTypeSpecifier fromList && to is ListTypeSpecifier toList)
                return CanBeCast(fromList.elementType, toList.elementType);
            else if (from is IntervalTypeSpecifier fromInterval && to is IntervalTypeSpecifier toInterval)
                return CanBeCast(fromInterval.pointType, toInterval.pointType);
            else return false;
        }

        // Implicit conversions table is here:
        // https://cql.hl7.org/09-b-cqlreference.html#convert
        internal bool HasImplicitConversion(TypeSpecifier from, TypeSpecifier to)
        {
            if (from is ChoiceTypeSpecifier fromChoice)
            {
                if (to is ChoiceTypeSpecifier toChoice)
                    return fromChoice.choice?.Any(ft => toChoice.choice?.Any(tt => HasImplicitConversion(ft, tt)) ?? false) ?? false;
                else
                    return fromChoice.choice?.Any(ft => HasImplicitConversion(ft, to)) ?? false;
            }
            else if (to is ChoiceTypeSpecifier toChoice)
            {
                return toChoice.choice?.Any(tt => HasImplicitConversion(from, tt)) ?? false;
            }
            else if (from is TupleTypeSpecifier fromTuple
                && to is TupleTypeSpecifier toTupleType)
            {
                // Tuple types are compatible if:
                // * every element in from exists in to
                // * every element in to exists in from
                // * every element in from is implicitly convertible to the element in to
                if (fromTuple.element?.Length != toTupleType.element?.Length)
                    return false;
                for (int i = 0; i < fromTuple.element?.Length; i++)
                {
                    var fromElement = fromTuple.element[i];
                    var fromElementType = fromElement.elementType;
                    var found = false;
                    for (int j = 0; j < toTupleType.element?.Length; j++)
                    {
                        var toElement = toTupleType.element[j];
                        var toElementType = toElement.elementType;
                        if (fromElement.name == toElement.name)
                        {
                            // written for easier debugging
                            if (IsExactMatch(fromElementType, toElementType))
                                found = true;
                            else if (IsSubtype(fromElementType, toElementType))
                                found = true;
                            else if (CanBeCast(fromElementType, toElementType))
                                found = true;
                            else if (HasImplicitConversion(fromElementType, toElementType))
                                found = true;
                            break;
                        }
                    }
                    // The from element either has no same-named to element, or the
                    // matched element is not convertible: the tuples are incompatible.
                    if (!found)
                        return false;
                }
                // Every from element was matched and is convertible. Because the
                // element counts are equal and element names are unique within a
                // tuple, this also guarantees every to element is covered.
                return true;
            }
            else if (GetSystemImplicitConversionTargets(from).Any(t => t == to))
                return true;
            else if (HasImplicitConversionThroughModel(from, to))
                return true;
            return false;
        }

        // Single source of truth for system-level implicit conversions.
        // Used by both HasImplicitConversion and GetImplicitConversionTargets.
        // See https://cql.hl7.org/09-b-cqlreference.html#convert
        private static IEnumerable<TypeSpecifier> GetSystemImplicitConversionTargets(TypeSpecifier from)
        {
            if (from == SystemTypes.IntegerType)
            {
                yield return SystemTypes.LongType;
                yield return SystemTypes.DecimalType;
                yield return SystemTypes.QuantityType;
            }
            else if (from == SystemTypes.LongType)
            {
                yield return SystemTypes.DecimalType;
                yield return SystemTypes.QuantityType;
            }
            else if (from == SystemTypes.DecimalType)
            {
                yield return SystemTypes.QuantityType;
            }
            else if (from == SystemTypes.DateType)
            {
                yield return SystemTypes.DateTimeType;
            }
            else if (from == SystemTypes.CodeType)
            {
                yield return SystemTypes.ConceptType;
            }
            else if (from == SystemTypes.ValueSetType)
            {
                yield return SystemTypes.CodeType.ToListType();
            }
        }

        internal bool IsSimpleType(TypeSpecifier typeSpecifier)
        {
            if (typeSpecifier is NamedTypeSpecifier fromNts)
            {
                var typeInfo = ModelProvider.FindTypeInfoByNamedType(fromNts);
                return typeInfo.Type is Model.SimpleTypeInfo;
            }
            return false;
        }

        internal bool IsClassType(TypeSpecifier typeSpecifier)
        {
            if (typeSpecifier is IntervalTypeSpecifier || typeSpecifier is ListTypeSpecifier)
                return true;
            if (typeSpecifier is NamedTypeSpecifier fromNts)
            {
                var typeInfo = ModelProvider.FindTypeInfoByNamedType(fromNts);
                return typeInfo.Type is Model.ClassInfo;
            }
            return false;
        }

        // The declared type is an interval and the invocation type can be promoted to an interval of that type
        // Presumably 
        internal bool CanBePromoted(TypeSpecifier from, IntervalTypeSpecifier to)
        {
            if (IsValidIntervalType(from.ToIntervalType()))
            {
                return GetCoercionCost(from, to.pointType) switch
                {
                    CoercionCost.Incompatible => false,
                    _ => true
                };
            }
            else return false;
        }

        internal bool CanBeDemoted(ListTypeSpecifier from, TypeSpecifier to)
        {
            var fromDegree = ListDegree(from);
            var toDegree = ListDegree(to);
            if ((fromDegree - toDegree) == 1)
                return GetCoercionCost(from.elementType, to) switch
                {
                    CoercionCost.Incompatible => false,
                    _ => true
                };
            return false;
        }




        // The invocation type of the argument is an interval and can be demoted to the declared type
        // Note that whether an interval is a point interval or not cannot be known at compile time.
        // This type of conversion will issue a warning and could fail at runtime.
        internal bool CanBeDemoted(IntervalTypeSpecifier from, TypeSpecifier to) =>
            GetCoercionCost(from.pointType, to) switch
            {
                CoercionCost.Incompatible => false,
                _ => true
            };

        // The declared type is a list and the invocation type can be promoted to a list of that type
        internal bool CanBePromoted(TypeSpecifier from, ListTypeSpecifier to)
        {
            var fromDegree = ListDegree(from);
            var toDegree = ListDegree(to);
            if ((toDegree - fromDegree) == 1)
                return GetCoercionCost(from, to.elementType) switch
                {
                    CoercionCost.Incompatible => false,
                    _ => true
                };
            else return false;

        }

        internal bool CanBeExplicitlyCast(TypeSpecifier from, TypeSpecifier to) =>
            IsSubtype(from, to) || CanBeCast(from, to);

        internal bool IsValidIntervalType(IntervalTypeSpecifier typeSpecifier) =>
            SystemTypes.IntervalPointTypes.Contains(typeSpecifier.pointType);

        internal bool HasConversionToIntervalThroughModel(TypeSpecifier type, [NotNullWhen(true)] out TypeSpecifier? intervalPointType)
        {
            if (type is NamedTypeSpecifier fromNts)
            {
                if (ModelProvider.TryMakeQualifiedNameFromType(fromNts, out var fromQualified))
                {
                    foreach (var conversion in ModelConversions(fromQualified!))
                    {
                        var to = conversion.To.Trim();
                        if (to.StartsWith("Interval<"))
                        {
                            var pointTypeName = to[9..^1];
                            var typeName = ModelProvider.TryGetUrlPrefixedName(pointTypeName);
                            intervalPointType = new NamedTypeSpecifier { name = new System.Xml.XmlQualifiedName(typeName) };
                            return true;
                        }
                    }
                }
            }
            intervalPointType = null;
            return false;
        }

        // The conversions from a type that the models the library uses declare for it or for its base types, one for each
        // type they convert to: the type's own, or that of its nearest base type.
        private IEnumerable<ModelConversion> ModelConversions(string fromQualified) =>
            ModelProvider.FindConversions(fromQualified)
                .Where(conversion => UsesModel?.Invoke(conversion.Model) ?? true)
                .DistinctBy(conversion => conversion.To);

        internal bool HasImplicitConversionThroughModel(TypeSpecifier from, TypeSpecifier to) =>
            FunctionRefForModelConversion(from, to) is not null;

        private FunctionRef? FunctionRefForModelConversion(TypeSpecifier from, TypeSpecifier to)
        {
            var fromValue = typeString(from);
            var toValue = typeString(to);
            if (fromValue is not null && toValue is not null)
            {
                if (ModelConversions(fromValue).FirstOrDefault(conversion => conversion.To == toValue) is { Function: var qualifiedFunctionName })
                {
                    var lastDot = qualifiedFunctionName.LastIndexOf('.');
                    if (lastDot >= 0)
                    {
                        var libraryName = qualifiedFunctionName[..lastDot];
                        var functionName = qualifiedFunctionName[(lastDot + 1)..];
                        var @ref = new FunctionRef
                        {
                            libraryName = libraryName,
                            name = functionName,
                        };
                        return ConversionSignatures.MarkAsConversion(@ref);
                    }
                }
            }
            return null;
            string? typeString(TypeSpecifier type) =>
                type switch
                {
                    NamedTypeSpecifier nts when ModelProvider.TryMakeQualifiedNameFromType(nts, out var fromQualified) => fromQualified,
                    IntervalTypeSpecifier interval => $"Interval<{typeString(interval.pointType)}>",
                    ListTypeSpecifier list => $"List<{typeString(list.elementType)}>",
                    _ => null
                };
        }

        /// <summary>
        /// Returns all types that the given type can be implicitly converted to.
        /// This includes both system-level implicit conversions (e.g., Code → Concept,
        /// ValueSet → List&lt;Code&gt;), structural propagation for List and Interval types,
        /// and model-level conversions (e.g., FHIR.CodeableConcept → Concept via FHIRHelpers).
        /// </summary>
        internal IEnumerable<TypeSpecifier> GetImplicitConversionTargets(TypeSpecifier from)
        {
            // System-level implicit conversions (shared with HasImplicitConversion)
            foreach (var target in GetSystemImplicitConversionTargets(from))
                yield return target;

            if (from is ListTypeSpecifier listFrom)
            {
                // Propagate element-level conversion targets: List<X> → List<Y> for each Y in targets(X)
                foreach (var elementTarget in GetImplicitConversionTargets(listFrom.elementType))
                    yield return elementTarget.ToListType();
            }
            else if (from is IntervalTypeSpecifier intervalFrom)
            {
                // Propagate point-type conversion targets: Interval<X> → Interval<Y> for each Y in targets(X)
                foreach (var pointTarget in GetImplicitConversionTargets(intervalFrom.pointType))
                    yield return pointTarget.ToIntervalType();
            }

            // Model-level implicit conversions
            if (from is NamedTypeSpecifier fromNts
                && ModelProvider.TryMakeQualifiedNameFromType(fromNts, out var fromQualified))
            {
                foreach (var conversion in ModelConversions(fromQualified!))
                {
                    var urlPrefixedName = ModelProvider.TryGetUrlPrefixedName(conversion.To);
                    if (urlPrefixedName is not null)
                    {
                        yield return new NamedTypeSpecifier { name = new System.Xml.XmlQualifiedName(urlPrefixedName) };
                    }
                }
            }
        }

        /// <summary>
        /// Converts a value of a model type to the System value its model declares an implicit conversion to
        /// (FHIR.date to Date through FHIRHelpers.ToDate, for example). A choice is converted alternative by
        /// alternative, by its run-time type. A value whose type has no such conversion, or whose nearest class with a
        /// conversion has more than one, is returned unchanged.
        /// </summary>
        /// <remarks>
        /// For an operand declared as <c>Any</c>, which every type matches as a subtype, so that
        /// <see cref="Coerce"/> never converts the argument, but whose operator only knows System values.
        /// The expression is repeated once for every alternative of a choice, so pass a reference.
        /// When the models the library uses declare no conversion, that of another model is taken: the operator would
        /// otherwise test a value it does not know and give the wrong result without an error.
        /// </remarks>
        internal Expression ConvertModelValueToSystemValue(Expression expression)
        {
            var type = expression.resultTypeSpecifier;
            if (type is not ChoiceTypeSpecifier)
                return ModelConversionTarget(type) is { } found ? found.Provider.Coerce(expression, found.Target).Result : expression;

            var caseItems = ElmFactory.FlattenChoice(type)
                .Distinct()
                .Select(alternative => (alternative, found: ModelConversionTarget(alternative)))
                .Where(conversion => conversion.found is not null)
                .Select(conversion => new CaseItem
                {
                    when = IsOfType(expression, conversion.alternative),
                    then = AsType(conversion.found!.Value.Provider.Coerce(AsType(expression, conversion.alternative), conversion.found.Value.Target).Result, SystemTypes.AnyType),
                    locator = expression.locator,
                }.WithResultType(SystemTypes.AnyType))
                .ToArray();
            if (caseItems.Length == 0)
                return expression;
            return new Case
            {
                caseItem = caseItems,
                @else = AsType(expression, SystemTypes.AnyType),
                locator = expression.locator,
            }.WithResultType(SystemTypes.AnyType);

            static Expression AsType(Expression operand, TypeSpecifier type) =>
                operand.resultTypeSpecifier == type
                    ? operand
                    : new As
                    {
                        operand = operand,
                        asTypeSpecifier = type,
                        asType = (type as NamedTypeSpecifier)?.name,
                        locator = operand.locator,
                    }.WithResultType(type);
        }

        // The run-time test whether a value of a choice is of one of its alternatives.
        private static Expression IsOfType(Expression expression, TypeSpecifier alternative) =>
            new Is
            {
                operand = expression,
                isTypeSpecifier = alternative,
                isType = (alternative as NamedTypeSpecifier)?.name,
                locator = expression.locator,
            }.WithResultType(SystemTypes.BooleanType);

        /// <summary>
        /// The one type that <paramref name="from"/>, or else its nearest base class with a conversion, converts to, with
        /// the provider that converts to it, or <see langword="null"/> when there is none or that class converts to several.
        /// The models the library uses are searched first, and all models only when those declare no conversion.
        /// </summary>
        private (TypeSpecifier Target, CoercionProvider Provider)? ModelConversionTarget(TypeSpecifier from)
        {
            if (from is not NamedTypeSpecifier named
                || !ModelProvider.TryMakeQualifiedNameFromType(named, out var qualified))
                return null;
            // A conversion to an interval or a list has no single named type to convert to, so it is passed over.
            var conversions = ModelConversions(qualified!)
                .Select(conversion => (conversion.From, To: ModelProvider.TryGetUrlPrefixedName(conversion.To)))
                .Where(conversion => conversion.To is not null)
                .ToArray();
            if (conversions.Length == 0)
                return UsesModel is null ? null : new CoercionProvider(ModelProvider, Options).ModelConversionTarget(from);
            var targets = conversions
                .TakeWhile(conversion => conversion.From == conversions[0].From)
                .Select(conversion => conversion.To)
                .Distinct()
                .ToArray();
            return targets is [var only]
                ? (new NamedTypeSpecifier { name = new System.Xml.XmlQualifiedName(only) }, this)
                : null;
        }

        private int ListDegree(TypeSpecifier type) =>
            type switch
            {
                ListTypeSpecifier list => 1 + ListDegree(list.elementType),
                _ => 0
            };


    }
}
