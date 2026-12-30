/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Hl7.Cql.Abstractions;
using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.CqlToElm.Grammar;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Visitors
{
    internal partial class ExpressionVisitor
    {
        internal static bool EnableDebugAssertions = true;

        //     | expression intervalOperatorPhrase expression                                                  #timingExpression
        public override Expression VisitTimingExpression([NotNull] cqlParser.TimingExpressionContext context)
        {
            var expressionChildren = context.expression();
            var lhs = Visit(expressionChildren[0]);
            var rhs = Visit(expressionChildren[1]);

            var phrase = context.intervalOperatorPhrase() switch
            {
                cqlParser.ConcurrentWithIntervalOperatorPhraseContext ctx => HandleConcurrentWith(ctx, lhs, rhs),
                cqlParser.IncludesIntervalOperatorPhraseContext ctx       => HandleIncludes(ctx, lhs, rhs),
                cqlParser.IncludedInIntervalOperatorPhraseContext ctx     => HandleIncludedIn(ctx, lhs, rhs),
                cqlParser.BeforeOrAfterIntervalOperatorPhraseContext ctx  => HandleBeforeOrAfter(ctx, lhs, rhs),
                cqlParser.WithinIntervalOperatorPhraseContext ctx         => HandleWithin(ctx, lhs, rhs),
                cqlParser.MeetsIntervalOperatorPhraseContext ctx          => HandleMeets(ctx, lhs, rhs),
                cqlParser.OverlapsIntervalOperatorPhraseContext ctx       => HandleOverlaps(ctx, lhs, rhs),
                cqlParser.StartsIntervalOperatorPhraseContext ctx         => HandleStarts(ctx, lhs, rhs),
                cqlParser.EndsIntervalOperatorPhraseContext ctx           => HandleEnds(ctx, lhs, rhs),

                var unknown => new Null()
                    .WithResultType(SystemTypes.AnyType)
                    .AddError($"Interval operator phrase '{unknown?.GetText()}' is not supported.")
                    .WithLocator(context.Locator()),
            };

            // A membership test is left as in and contains are, which take a precision on an interval of any point type.
            if (!IsMembership(phrase))
                ReportIncomparablePoints(phrase);
            return phrase;
        }

        /// <summary>
        /// Whether <paramref name="expression"/> tests if a value or an interval lies in a list or an interval, or the reverse.
        /// Whether a point lies properly in an interval is not one of these: it compares the point with the boundaries, and
        /// takes a precision for dates and times only.
        /// </summary>
        private static bool IsMembership(Expression expression) => expression switch
        {
            In or Contains or IncludedIn or Includes or ProperIncludedIn or ProperIncludes => true,
            ProperIn { operand: [_, var container] }                                       => container.resultTypeSpecifier is ListTypeSpecifier,
            ProperContains { operand: [var container, _] }                                 => container.resultTypeSpecifier is ListTypeSpecifier,
            _                                                                              => false,
        };

        /// <summary>
        /// Reports a comparison that resolves although its points cannot be compared as it asks, as a call that does not
        /// resolve: with a precision, when the points are numbers or quantities, as only dates and times have one; and
        /// between two intervals of <c>Any</c>, such as <c>Interval[null, null]</c>, for the operators that need to
        /// know the point type. An operand with an error of its own is not reported again.
        /// </summary>
        private void ReportIncomparablePoints(Expression comparison)
        {
            if (comparison is not BinaryExpression { operand: [var left, var right] })
                return;

            DateTimePrecision? precision = comparison is IHasPrecision { precisionSpecified: true } withPrecision ? withPrecision.precision : null;
            var numbersWithPrecision = precision is not null
                && (isNumber(left.resultTypeSpecifier) || isNumber(right.resultTypeSpecifier));
            var unknownPoints = comparison is Meets or MeetsBefore or MeetsAfter or Overlaps or OverlapsBefore or OverlapsAfter or SameOrBefore or SameOrAfter
                && isIntervalOfAny(left.resultTypeSpecifier) && isIntervalOfAny(right.resultTypeSpecifier);
            if ((!numbersWithPrecision && !unknownPoints) || comparison.GetErrors().Any(error => error.errorSeverity == ErrorSeverity.error))
                return;

            var arguments = CreateArgArray(left, right, precision is { } named ? ElmFactory.PhrasePrecision(Enum.GetName(named)!) : null);
            comparison
                .AddError(MessagingProvider.CouldNotResolveFunction(comparison.GetType().Name, arguments))
                .WithResultType(SystemTypes.AnyType);

            static bool isNumber(TypeSpecifier type) => (PointType(type) ?? type).IsNumericType();
            static bool isIntervalOfAny(TypeSpecifier type) => PointType(type) == SystemTypes.AnyType;
        }

        /// <summary>
        /// The start or end of <paramref name="operand"/> that <paramref name="keyword"/> (<c>starts</c>, <c>ends</c>,
        /// <c>start</c> or <c>end</c>) takes. It goes through the invocation builder, so a model type that converts to an
        /// interval, such as a FHIR <c>Period</c>, is converted first, and an operand without a start or end, such as a
        /// point, is reported at the keyword.
        /// </summary>
        private Expression StartOrEnd(IParseTree keyword, Expression operand) =>
            InvocationBuilder.Invoke(keyword.GetText() is "starts" or "start" ? SystemLibrary.Start : SystemLibrary.End, operand)
                             .WithLocator(keyword.Locator()!);

        /// <summary>
        /// <paramref name="membership"/> of an interval made from <paramref name="point"/>, and the point is not null: a
        /// null, inclusive boundary would be read as unbounded, so the specification adds the null test.
        /// </summary>
        private Expression AndNotNull(Expression membership, Expression point, ParserRuleContext context)
        {
            var isNull = InvocationBuilder.Invoke(SystemLibrary.IsNull, point).WithLocator(context.Locator());
            var notNull = InvocationBuilder.Invoke(SystemLibrary.Not, isNull).WithLocator(context.Locator());
            return InvocationBuilder.Invoke(SystemLibrary.And, membership, notNull).WithLocator(context.Locator());
        }

        private Expression HandleWithin(cqlParser.WithinIntervalOperatorPhraseContext context, Expression lhs, Expression rhs)
        {
            // ('starts' | 'ends' | 'occurs')? 'properly'? 'within' quantity 'of' ('start' | 'end')?
            var quantity = ParseQuantity(context.quantity());
            var properly = false;
            foreach (var child in context.children)
            {
                if (child is not ITerminalNode keyword)
                    continue;
                switch (keyword.GetText())
                {
                    // 'starts'/'ends' take the point of the left operand, so a left operand without a start or end,
                    // such as a point, is reported at the keyword, once.
                    case "starts" or "ends":
                        lhs = StartOrEnd(keyword, lhs);
                        if (lhs.HasOwnError())
                            return UnresolvedIn(context, lhs, rhs, quantity);
                        break;
                    // 'start of'/'end of' takes the point of the right operand, so a right operand without a start
                    // or end, such as a point, is reported by the invocation builder. TODO(#2164): a model type that
                    // converts to an interval, such as a FHIR Period, is still taken as it is, so the keyword is ignored.
                    case "start" or "end" when rhs.resultTypeSpecifier is IntervalTypeSpecifier || !ConvertsToInterval(rhs.resultTypeSpecifier):
                        rhs = StartOrEnd(keyword, rhs);
                        if (rhs.HasOwnError())
                            return UnresolvedIn(context, lhs, rhs, quantity);
                        break;
                    case "properly":
                        properly = true;
                        break;
                    case "occurs":
                        // 'occurs' is optional and ignored: "X occurs within Q of Y" means "X within Q of Y".
                        break;
                }
            }

            var rhsClosed = properly ? ElmFactory.Literal(false) : ElmFactory.Literal(true);

            // A closed interval around a null point has null, inclusive boundaries, which membership
            // treats as unbounded, so the spec requires "and B is not null" for a point B, including the
            // start or end of an interval. An open boundary that is null is unknown, so the 'properly'
            // form needs no guard.
            Expression? guardedPoint = null;
            Expression low, high;

            if (rhs.resultTypeSpecifier is IntervalTypeSpecifier)
            {
                low = InvocationBuilder.Invoke(SystemLibrary.Start, rhs);
                high = InvocationBuilder.Invoke(SystemLibrary.End, rhs);
            }
            else
            {
                if (!properly)
                    guardedPoint = rhs;
                low = high = rhs;
            }

            rhs = InvocationBuilder.Invoke(SystemLibrary.Interval,
                                           Offset(SystemLibrary.Subtract, low, quantity),
                                           Offset(SystemLibrary.Add, high, quantity),
                                           rhsClosed,
                                           rhsClosed);

            // The spec defines within as interval membership of a point. An interval on the left, which 'starts' or
            // 'ends' did not reduce to a point, lies within the widened interval when it is included in it, as
            // 'during' reads an interval on the left. 'properly' only opens the widened interval, as for a point.
            // A model value that converts to an interval, such as a FHIR Period, is an interval here too, and a choice
            // is one where none of its point alternatives fits.
            var membership = (ReadsLeftAsInterval([lhs, rhs], pointFirst: true)
                    ? InvocationBuilder.Invoke(SystemLibrary.IncludedIn, lhs, rhs)
                    : InvocationBuilder.Invoke(MatchMembership(SystemLibrary.In, lhs, rhs)))
                .WithId()
                .WithLocator(context.Locator());

            return guardedPoint is null ? membership : AndNotNull(membership, guardedPoint, context);
        }

        /// <summary>
        /// <paramref name="point"/> moved by the quantity of a timing phrase, through <paramref name="function"/>
        /// (<see cref="SystemLibrary.Subtract"/> or <see cref="SystemLibrary.Add"/>).
        /// </summary>
        /// <remarks>
        /// A quantity of unit <c>'1'</c>, which a quantity written without a unit has, moves a number, but a date or
        /// time cannot be moved by it, so that is reported on the quantity rather than left to fail when evaluated.
        /// </remarks>
        private Expression Offset(OverloadedFunctionDef function, Expression point, Quantity quantity)
        {
            var offset = InvocationBuilder.Invoke(function, point, quantity);
            if (quantity is { unit: UCUMUnits.Default, valueSpecified: true }
                && (offset.resultTypeSpecifier == SystemTypes.DateType
                    || offset.resultTypeSpecifier == SystemTypes.DateTimeType
                    || offset.resultTypeSpecifier == SystemTypes.TimeType))
            {
                var value = quantity.value.ToString(CultureInfo.InvariantCulture);
                var message = $"A date or time cannot be moved by the quantity {value} '1'; give it a temporal unit, such as {value} days.";
                // Within moves two points by the same quantity, so the error may already be there.
                if (!quantity.GetErrors().Any(error => error.message == message))
                    quantity.AddError(message);
            }
            return offset;
        }

        private Expression HandleIncludedIn(cqlParser.IncludedInIntervalOperatorPhraseContext context, Expression lhs, Expression rhs)
        {
            bool properly = false;
            var firstToken = context.GetChild(0).GetText();
            if (firstToken is "starts" or "ends")
            {
                lhs = StartOrEnd(context.GetChild(0), lhs);
                if (lhs.HasOwnError())
                    return UnresolvedIn(context, lhs, rhs);
            }
            else if (firstToken == "properly")
                properly = true;
            if (context.ChildCount > 1)
            {
                var secondToken = context.GetChild(1).GetText();
                if (secondToken == "properly")
                    properly = true;
            }
            var precision = Precision(context.dateTimePrecisionSpecifier());

            var args = CreateArgArray(lhs, rhs, precision);

            // If we use only the overload matching here, we will end up with the wrong pick.
            // Specifically, expressions like:
            // Interval[1, 10] included in Interval[null, null]
            // Will cause the generic operand T to be cheapestly resolved as Any matching the
            // T, Interval<T> overload, which produces a ProperIn.
            // This is incorrect, as this expression should be a ProperIncludedIn.
            // A model value that converts to an interval, such as a FHIR Period, is an interval here too, as the
            // reference translator has it: E.period during "Measurement Period" is IncludedIn(FHIRHelpers.ToInterval(E.period), ...).
            // Not when the other operand is a list: E.period included in { E.period } asks whether the Period is an element.
            // A choice is resolved once, to a point or to an interval.
            var lhsIsCollection = lhs.resultTypeSpecifier is IntervalTypeSpecifier or ListTypeSpecifier
                                  || (rhs.resultTypeSpecifier is not ListTypeSpecifier && ReadsLeftAsInterval(args));
            var function = (properly, lhsIsCollection) switch
            {
                (true, true)   => SystemLibrary.ProperIncludedIn,
                (true, false)  => SystemLibrary.ProperIn,
                (false, true)  => SystemLibrary.IncludedIn,
                (false, false) => SystemLibrary.In,
            };
            if (ListIncludedInInterval(properly, function, args) is { } listIncluded)
                return listIncluded
                    .WithId()
                    .WithLocator(context.Locator());
            var expression = lhsIsCollection
                ? InvocationBuilder.Invoke(function, args)
                : InvocationBuilder.Invoke(MatchMembership(function, args));
            Debug.Assert(!EnableDebugAssertions || expression.GetErrors().All(e => e.errorSeverity != ErrorSeverity.error));
            return expression
                .WithId()
                .WithLocator(context.Locator());
        }

        // What included in or during gives for a list on the left and an interval, or a choice with an interval
        // alternative, on the right; null where the operands are not such a pair or are left to overload resolution.
        private Expression? ListIncludedInInterval(bool properly, OverloadedFunctionDef function, Expression[] args)
        {
            if (args[0].resultTypeSpecifier is not ListTypeSpecifier list || !IsIntervalOperand(args[1].resultTypeSpecifier, choice: true))
                return null;

            var match = InvocationBuilder.MatchSignature(function, args);
            // Neither operand promoted or demoted: a list included in a list alternative of the choice on the right.
            if (match.Compatible && match.Arguments[0].Cost != CoercionCost.ListDemotion && match.Arguments[1].Cost != CoercionCost.ListPromotion)
                return null;

            // A list of choices is demoted where in demotes it, and its point alternatives are compared.
            var element = InnermostElement(list);
            if (element is ChoiceTypeSpecifier
                && MatchMembership(properly ? SystemLibrary.ProperIn : SystemLibrary.In, args) is { Compatible: true } membership)
                return InvocationBuilder.Invoke(membership);

            if (!match.Compatible)
                return null;

            // An interval on the right is not promoted to a list, which would test whether the list holds only that
            // value, and a list of intervals is not demoted to the interval it holds. Both are reported, as in reports an
            // interval taken as an element. A point alternative of a choice on the right is promoted, as in promotes it:
            // { 'a' } included in O.value, with O a FHIR Observation, compares two lists of strings. That is reported too
            // when the elements also fit an interval alternative, as in { DT } included in O.value: the promotion would
            // leave out the values of that alternative.
            var takesInterval = match.Arguments[1].Cost == CoercionCost.ListPromotion
                ? args[1].resultTypeSpecifier is not ChoiceTypeSpecifier || HoldsInterval(match.Arguments[1]) || elementsFitInterval()
                : IsIntervalOperand(element, choice: true);
            return takesInterval
                ? UnresolvedMembership(properly ? new ProperIncludedIn() : new IncludedIn(), match, args[0], args[1], precision: args.ElementAtOrDefault(2))
                : null;

            bool elementsFitInterval() =>
                InvocationBuilder.MatchSignature(IntervalOverloads(SystemLibrary.In, 1), new Null().WithResultType(element!), args[1])
                    is { Compatible: true } or { IsAmbiguous: true };
        }

        // | 'overlaps' ('before' | 'after')? dateTimePrecisionSpecifier?                                                          #overlapsIntervalOperatorPhrase
        private Expression HandleOverlaps(cqlParser.OverlapsIntervalOperatorPhraseContext context, Expression lhs, Expression rhs) =>
            HandleBeforeOrAfterVariant(context, SystemLibrary.Overlaps, SystemLibrary.OverlapsBefore, SystemLibrary.OverlapsAfter,
                CreateArgArray(lhs, rhs, Precision(context.dateTimePrecisionSpecifier())));

        /// <summary>
        /// The call that <c>meets</c> or <c>overlaps</c> stands for, which has an operator of its own for the phrase alone,
        /// followed by <c>before</c> and followed by <c>after</c>.
        /// </summary>
        private Expression HandleBeforeOrAfterVariant(ParserRuleContext context, SystemFunction plain, SystemFunction before, SystemFunction after, Expression[] args)
        {
            var boa = context.ChildCount > 1 && context.GetChild(1) is ITerminalNode term ? term.GetText() : null;
            var function = boa switch
            {
                null => plain,
                "before" => before,
                "after" => after,
                _ => throw new InvalidOperationException($"Parser returned unknown token '{boa}' in the interval expression '{context.GetText()}'.")
            };
            return InvocationBuilder.Invoke(function, args).WithLocator(context.Locator());
        }

        /// <summary>
        /// The <c>In</c> a timing phrase stands for when one of its operands could not be resolved, so the
        /// error is reported once, on that operand, rather than again by overload resolution. The quantity of the
        /// phrase, if any, is not in the tree returned, so its own errors are carried by the <c>In</c>.
        /// </summary>
        private static Expression UnresolvedIn(ParserRuleContext context, Expression lhs, Expression rhs, Quantity? quantity = null)
        {
            var unresolved = new In { operand = [lhs, rhs] }
                .WithLocator(context.Locator())
                .WithId()
                .WithResultType(SystemTypes.BooleanType);
            foreach (var error in quantity?.GetErrors() ?? [])
                unresolved.AddError(error);
            return unresolved;
        }

        private static Expression[] CreateArgArray(
            Expression left,
            Expression right,
            Expression? precision) =>
            precision != null
                ? [left, right, precision]
                : [left, right];

        /// <summary>
        /// The closed interval from <paramref name="point"/> to itself, or null when the point is null, in the form
        /// the reference translator emits: <c>if point is null then null else Interval[point, point]</c>. A point that
        /// converts implicitly to the point type of the <paramref name="other"/> interval is converted first, so
        /// <c>Interval[6.0, 10.0] on or after 6</c> builds an <c>Interval&lt;Decimal&gt;</c> from <c>ToDecimal(6)</c>.
        /// A point that does not convert to that type and is not a valid interval point itself, such as a FHIR
        /// <c>instant</c> compared with an <c>Interval&lt;Date&gt;</c>, is converted to the point type it converts to
        /// implicitly (<c>DateTime</c>), so the interval is valid; overload resolution then reconciles the two intervals.
        /// </summary>
        private Expression PointInterval(Expression point, IntervalTypeSpecifier other)
        {
            if (point.resultTypeSpecifier != other.pointType
                && CoercionProvider.Coerce(point, other.pointType) is { Cost: CoercionCost.ImplicitToSimpleType or CoercionCost.ImplicitToClassType } converted)
                point = converted.Result;
            else if (!CoercionProvider.IsValidIntervalType(point.resultTypeSpecifier.ToIntervalType())
                     && CoercionProvider.GetImplicitConversionTargets(point.resultTypeSpecifier)
                                        .FirstOrDefault(t => t is NamedTypeSpecifier && CoercionProvider.IsValidIntervalType(t.ToIntervalType())) is { } pointType
                     && CoercionProvider.Coerce(point, pointType) is { Success: true } toPointType)
                point = toPointType.Result;
            var intervalType = point.resultTypeSpecifier.ToIntervalType();
            var interval = new Elm.Interval
            {
                low = point,
                high = point,
                lowClosed = true,
                highClosed = true,
            }.WithLocator(point.locator).WithResultType(intervalType);
            return ElmFactory.If(InvocationBuilder.Invoke(SystemLibrary.IsNull, point), ElmFactory.Null(intervalType), interval)
                             .WithLocator(point.locator);
        }

        /// <summary>
        /// <paramref name="expression"/> converted to the interval its model defines for it (a FHIR <c>Period</c> to
        /// <c>Interval&lt;DateTime&gt;</c> through <c>FHIRHelpers.ToInterval</c>), when <paramref name="point"/> is of
        /// the point type of that interval or converts to it implicitly, such as a <c>Date</c> or a FHIR <c>dateTime</c>
        /// to a <c>DateTime</c>; <see langword="null"/> otherwise, or when its type has no such conversion.
        /// </summary>
        private Expression? ToModelInterval(Expression expression, Expression point)
        {
            if (!CoercionProvider.HasConversionToIntervalThroughModel(expression.resultTypeSpecifier, out var pointType)
                || !(point.resultTypeSpecifier == pointType || convert(point, pointType) is not null))
                return null;
            return convert(expression, pointType.ToIntervalType());

            Expression? convert(Expression from, TypeSpecifier to) =>
                CoercionProvider.Coerce(from, to) is { Cost: CoercionCost.ImplicitToSimpleType or CoercionCost.ImplicitToClassType } converted
                    ? converted.Result
                    : null;
        }

        /// <summary>
        /// Whether <paramref name="type"/> is the type of a point that a timing phrase can compare with an interval
        /// as a point interval: not an interval, not <c>Any</c> or a choice (both left to overload resolution), not a
        /// model type that converts to an interval itself (such as FHIR <c>Period</c>), and a valid interval point
        /// type or implicitly convertible to one (such as FHIR <c>dateTime</c>).
        /// </summary>
        private bool IsIntervalPoint(TypeSpecifier type)
        {
            if (type is IntervalTypeSpecifier or ChoiceTypeSpecifier || type == SystemTypes.AnyType || ConvertsToInterval(type))
                return false;
            return CoercionProvider.IsValidIntervalType(type.ToIntervalType())
                   || CoercionProvider.GetImplicitConversionTargets(type)
                                      .Any(t => t is NamedTypeSpecifier && CoercionProvider.IsValidIntervalType(t.ToIntervalType()));
        }

        /// <summary>
        /// Whether <paramref name="type"/> is a model type that converts implicitly to an interval, such as FHIR
        /// <c>Period</c> (through <c>FHIRHelpers.ToInterval</c>).
        /// </summary>
        private bool ConvertsToInterval(TypeSpecifier type) =>
            CoercionProvider.HasConversionToIntervalThroughModel(type, out _);

        /// <summary>
        /// The <c>SameOrBefore</c> or <c>SameOrAfter</c> that <c>on or before</c>, <c>on or after</c>,
        /// <c>same or before</c> and <c>same or after</c> stand for.
        /// </summary>
        private Expression SameOrBeforeOrAfter(bool isBefore, Expression left, Expression right, Expression? precision)
        {
            (left, right) = PointAsInterval(left, right);
            return InvocationBuilder.Invoke(isBefore ? SystemLibrary.SameOrBefore : SystemLibrary.SameOrAfter,
                                            CreateArgArray(left, right, precision));
        }

        /// <summary>
        /// The operands of <c>SameOrBefore</c> or <c>SameOrAfter</c>, with a point compared with an interval made a point
        /// interval; any other operands are returned as they are.
        /// </summary>
        /// <remarks>
        /// These operators have no point-interval overloads, so, as the reference translator does whatever the interval
        /// promotion option says, a point compared with an interval becomes a point interval: <c>Interval[6, 10] on or
        /// after 6</c> is valid with interval promotion disabled. <c>Before</c> and <c>After</c> take the point as it is.
        /// </remarks>
        private (Expression Left, Expression Right) PointAsInterval(Expression left, Expression right)
        {
            // A model value that converts to an interval itself, such as a FHIR Period, is converted first when
            // the other operand is a point, as the reference translator does: E.period on or after @2020-01-01
            // compares FHIRHelpers.ToInterval(E.period) with a point interval.
            if (IsIntervalPoint(right.resultTypeSpecifier) && ToModelInterval(left, right) is { } leftInterval)
                left = leftInterval;
            else if (IsIntervalPoint(left.resultTypeSpecifier) && ToModelInterval(right, left) is { } rightInterval)
                right = rightInterval;

            return (left.resultTypeSpecifier, right.resultTypeSpecifier) switch
            {
                (IntervalTypeSpecifier interval, var point) when IsIntervalPoint(point) => (left, PointInterval(right, interval)),
                (var point, IntervalTypeSpecifier interval) when IsIntervalPoint(point) => (PointInterval(left, interval), right),
                _ => (left, right),
            };
        }

        // ('starts' | 'ends' | 'occurs')? quantityOffset? temporalRelationship dateTimePrecisionSpecifier? ('start' | 'end')?
        private Expression HandleBeforeOrAfter(cqlParser.BeforeOrAfterIntervalOperatorPhraseContext context,
            Expression lhs,
            Expression rhs)
        {
            // This is a straight port from
            // https://github.com/cqframework/clinical_quality_language/blob/67145e3444eb126c3d4ae44c7e98c0ed222bc0c5/Src/java/cql-to-elm/src/main/java/org/cqframework/cql/cql2elm/Cql2ElmVisitor.java#L2169
            // with some restructuring to to fit the C# style and conventions.
            // Written with the help of GTP-4.1, using the following prompt:
            // "Here is some Java code that parses the BeforeOrAfterIntervalOperatorPhrase: <insert Java code here>.
            // Port this code to C# and replace the current HandleBeforeOrAfter. Where Java creates Elm nodes (e.g. in Java of.createSameOrBefore),
            // use the equivalent C# call with the InvocationBuilder, for example InvocationBuilder.Invoke(SystemLibrary.SameOrBefore) is the same as the Java above."
            // Note that I added a conversion to Point Intervals for the left and right operands, which is something that
            // the original Java code does in the method resolution, but we do not - so I added it (see PointAsInterval).
            Expression left = lhs;
            Expression right = rhs;

            bool isBefore = false;
            bool isInclusive = false;

            // Handle point selectors (starts/ends/start/end). An operand without a start or end, such as a point, is
            // reported at the keyword, once: the comparison built on it would only add errors of its own.
            foreach (var child in context.children)
            {
                var keyword = child.GetText();
                if (keyword is not ("starts" or "ends" or "start" or "end"))
                    continue;
                var onLeft = keyword is "starts" or "ends";
                var point = StartOrEnd(child, onLeft ? left : right);
                if (onLeft)
                    left = point;
                else
                    right = point;
                if (point.HasOwnError())
                    return UnresolvedIn(context, left, right,
                        context.quantityOffset() is { } offset ? ParseQuantity(offset.quantity()) : null);
            }

            // Parse temporal relationship
            foreach (var child in context.temporalRelationship().children)
            {
                switch (child.GetText())
                {
                    case "before":
                        isBefore = true;
                        continue;
                    case "on or":
                    case "or on":
                        isInclusive = true;
                        continue;
                }
            }

            var dateTimePrecision = Precision(context.dateTimePrecisionSpecifier());

            // No quantity offset, so a simple "a is before/after (or on) b"
            if (context.quantityOffset() == null)
            {
                var comparison = isInclusive
                    ? SameOrBeforeOrAfter(isBefore, left, right, dateTimePrecision)
                    : InvocationBuilder.Invoke(isBefore ? SystemLibrary.Before : SystemLibrary.After, CreateArgArray(left, right, dateTimePrecision));
                return comparison.WithLocator(context.Locator());
            }

            // Otherwise, deal with a quantity offset, so something like "a is 7 days before/after b".
            var quantity = ParseQuantity(context.quantityOffset().quantity());

            // Adjust left/right for interval types - left and right are points from here on.
            if (left.resultTypeSpecifier is IntervalTypeSpecifier)
            {
                left = isBefore
                           ? InvocationBuilder.Invoke(SystemLibrary.End, left)
                           : InvocationBuilder.Invoke(SystemLibrary.Start, left);
            }
            if (right.resultTypeSpecifier is IntervalTypeSpecifier)
            {
                right = isBefore
                            ? InvocationBuilder.Invoke(SystemLibrary.Start, right)
                            : InvocationBuilder.Invoke(SystemLibrary.End, right);
            }

            var offsetRel = context.quantityOffset().offsetRelativeQualifier();
            var exclRel = context.quantityOffset().exclusiveRelativeQualifier();

            // If the offset has no relative qualifier (less than, more than), so looks
            // like "x 7 days before y", we're comparing points, so use a SameAs and return.
            if (offsetRel == null && exclRel == null)
            {
                // Use SameAs
                // For a Before, subtract the quantity from the right operand
                // For an After, add the quantity to the right operand
                right = Offset(isBefore ? SystemLibrary.Subtract : SystemLibrary.Add, right, quantity);
                return InvocationBuilder.Invoke(SystemLibrary.SameAs, CreateArgArray(left, right,dateTimePrecision))
                                        .WithLocator(context.Locator());
            }

            // Otherwise, we have a relative qualifier, so we need to handle the more complex cases.
            // Expressions like "x 7 days more than before y" or "x 7 days less than after y".
            var isOffsetInclusive = offsetRel != null;
            var qualifier = offsetRel?.GetText() ?? exclRel.GetText();

            switch (qualifier)
            {
                case "more than":
                case "or more":
                    // For More Than/Or More, Use a Before/After/SameOrBefore/SameOrAfter
                    if (isBefore)
                    {
                        right = Offset(SystemLibrary.Subtract, right, quantity);
                        var args = CreateArgArray(left, right, dateTimePrecision);

                        return !isOffsetInclusive
                                   ? InvocationBuilder.Invoke(SystemLibrary.Before, args)
                                                      .WithLocator(context.Locator())
                                   : InvocationBuilder.Invoke(SystemLibrary.SameOrBefore, args)
                                                      .WithLocator(context.Locator());
                    }
                    else
                    {
                        right = Offset(SystemLibrary.Add, right, quantity);
                        var args = CreateArgArray(left, right, dateTimePrecision);

                        return !isOffsetInclusive
                                   ? InvocationBuilder.Invoke(SystemLibrary.After, args)
                                                      .WithLocator(context.Locator())
                                   : InvocationBuilder.Invoke(SystemLibrary.SameOrAfter, args)
                                                      .WithLocator(context.Locator());
                    }

                case "less than":
                case "or less":
                    // For Less Than/Or Less, Use an In
                    var (lowerBound,upperBound) = isBefore
                        ? (Offset(SystemLibrary.Subtract, right, quantity),
                           right)
                        : (right,
                           Offset(SystemLibrary.Add, right, quantity));

                    // 3 days or less before -> [B - 3 days, B)
                    // less than 3 days before -> (B - 3 days, B)
                    // 3 days or less after -> (B, B + 3 days]
                    // less than 3 days after -> (B, B + 3 days)
                    var interval = isBefore
                                       ? InvocationBuilder.Invoke(
                                           SystemLibrary.Interval,
                                           lowerBound, upperBound, ElmFactory.Literal(isOffsetInclusive), ElmFactory.Literal(isInclusive)) :
                                       InvocationBuilder.Invoke(
                                           SystemLibrary.Interval,
                                           lowerBound, upperBound, ElmFactory.Literal(isInclusive), ElmFactory.Literal(isOffsetInclusive));

                    var inArgs = CreateArgArray(left, interval, dateTimePrecision);
                    var @in = InvocationBuilder.Invoke(SystemLibrary.In, inArgs).WithLocator(context.Locator());

                    // If the offset or comparison is inclusive, add a null check for B to ensure correct interpretation.
                    // B is the point the interval is made from: for an interval on the right, its start or end, which can
                    // be null when the interval is not. Otherwise, return the constructed in.
                    var result = isOffsetInclusive || isInclusive ? AndNotNull(@in, right, context) : @in;
                    // The In stands for a comparison here, not for a membership test the author wrote. It is reported once
                    // the And is built, which would cast an untyped In.
                    ReportIncomparablePoints(@in);
                    return result;
            }

            throw new InvalidOperationException("Unable to resolve interval operator phrase.");
        }

        // | 'meets'('before' | 'after') ? dateTimePrecisionSpecifier ?                                                             #meetsIntervalOperatorPhrase
        private Expression HandleMeets(cqlParser.MeetsIntervalOperatorPhraseContext context,
                Expression lhs,
                Expression rhs) =>
            HandleBeforeOrAfterVariant(context, SystemLibrary.Meets, SystemLibrary.MeetsBefore, SystemLibrary.MeetsAfter,
                CreateArgArray(lhs, rhs, Precision(context.dateTimePrecisionSpecifier())));

        //| 'starts' dateTimePrecisionSpecifier?                                                                                  #startsIntervalOperatorPhrase
        private Expression HandleStarts(cqlParser.StartsIntervalOperatorPhraseContext context,
                Expression lhs,
                Expression rhs) =>
            InvocationBuilder.Invoke(SystemLibrary.Starts, CreateArgArray(lhs, rhs, Precision(context.dateTimePrecisionSpecifier())))
                             .WithLocator(context.Locator());

        // | 'ends' dateTimePrecisionSpecifier?                                                                                    #endsIntervalOperatorPhrase
        private Expression HandleEnds(cqlParser.EndsIntervalOperatorPhraseContext context,
                Expression lhs,
                Expression rhs) =>
            InvocationBuilder.Invoke(SystemLibrary.Ends, CreateArgArray(lhs, rhs, Precision(context.dateTimePrecisionSpecifier())))
                             .WithLocator(context.Locator());

        //| 'properly'? 'includes' dateTimePrecisionSpecifier? ('start' | 'end')?
        private Expression HandleIncludes(cqlParser.IncludesIntervalOperatorPhraseContext context,
                Expression lhs,
                Expression rhs)
        {
            var firstKeyword = context.GetChild(0).GetText();
            var properly = firstKeyword == "properly";

            var precision = Precision(context.dateTimePrecisionSpecifier());

            // IntervalIncludes for 2 intervals
            // IntervalContains for 1 interval, 1 point
            if (context.children[^1].GetText() is "start" or "end")
                rhs = StartOrEnd(context.children[^1], rhs);

            var args = CreateArgArray(lhs, rhs, precision);

            if (properly)
                return InvocationBuilder.Invoke(SystemLibrary.ProperIncludes, args)
                                        .WithId()
                                        .WithLocator(context.Locator());
            else
                return InvocationBuilder.Invoke(SystemLibrary.Includes, args)
                                        .WithId()
                                        .WithLocator(context.Locator());
        }

        //: ('starts' | 'ends' | 'occurs')? 'same' dateTimePrecision? (relativeQualifier | 'as') ('start' | 'end')?               #concurrentWithIntervalOperatorPhrase
        private Expression HandleConcurrentWith(cqlParser.ConcurrentWithIntervalOperatorPhraseContext context,
                Expression lhs,
                Expression rhs)
        {
            var qualifier = (context.relativeQualifier() is { } tree ? tree.Parse() : CqlKeyword.As) ??
                throw new InvalidOperationException($"Parser returned an unknown relative time qualifier '{context.relativeQualifier().GetText()}' in a concurrent-with interval expression.");

            var first = context.GetChild(0);
            var leftPoint = first.Parse() switch
            {
                CqlKeyword.Starts or CqlKeyword.Ends => StartOrEnd(first, lhs),
                CqlKeyword.Same or CqlKeyword.Occurs => null,
                _ => throw new InvalidOperationException($"Parser returned an unknown keyword '{first.GetText()}' at the start of a concurrent-with interval expression.")
            };

            var last = context.children[^1];
            var rightPoint = last.Parse() switch
            {
                CqlKeyword.Start or CqlKeyword.End => StartOrEnd(last, rhs),
                var keyword when keyword == qualifier => null,
                _ => throw new InvalidOperationException($"Parser returned an unknown keyword '{last.GetText()}' at the end of a concurrent-with interval expression.")
            };

            lhs = leftPoint ?? lhs;
            rhs = rightPoint ?? rhs;
            // An operand without a start or end, such as a point, is reported at the keyword, once: the comparison built
            // on it would only add an error of its own.
            if (leftPoint?.HasOwnError() == true || rightPoint?.HasOwnError() == true)
                return UnresolvedIn(context, lhs, rhs);

            var precision = context.dateTimePrecision() is { } written ? Precision(written) : null;
            var expression = qualifier switch
            {
                CqlKeyword.Or_Before => SameOrBeforeOrAfter(isBefore: true, lhs, rhs, precision),
                CqlKeyword.Or_After => SameOrBeforeOrAfter(isBefore: false, lhs, rhs, precision),
                // The specification compares two points or two intervals, not a point with an interval, so a point is not
                // made an interval here.
                CqlKeyword.As => InvocationBuilder.Invoke(SystemLibrary.SameAs, CreateArgArray(lhs, rhs, precision)),
                _ => throw new InvalidOperationException("Cannot happen, we have already checked for all possible values of qualifier.")
            };
            return expression.WithLocator(context.Locator());
        }

    }
}
