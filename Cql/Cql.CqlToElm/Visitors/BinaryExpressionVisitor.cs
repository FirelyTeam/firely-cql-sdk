/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.CqlToElm.Grammar;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Visitors
{
    internal partial class ExpressionVisitor
    {
        //   expression 'and' expression                                                                   #andExpression
        public override Expression VisitAndExpression([NotNull] cqlParser.AndExpressionContext context)
        {
            var expressions = context.expression();
            var lhs = Visit(expressions[0]);
            var rhs = Visit(expressions[1]);

            var and = InvocationBuilder.Invoke(SystemLibrary.And, lhs, rhs);
            return and
                .WithId()
                .WithLocator(context.Locator());
        }

        // expressionTerm('+' | '-' | '&') expressionTerm                               #additionExpressionTerm
        public override Expression VisitAdditionExpressionTerm([NotNull] cqlParser.AdditionExpressionTermContext context)
        {
            var terms = context.expressionTerm();
            var lhs = Visit(terms[0]);
            var @operator = context.GetChild(1).GetText();
            var rhs = Visit(terms[1]);

            var invocation = @operator switch
            {
                "+" => InvocationBuilder.Invoke(SystemLibrary.Add, lhs, rhs),
                "-" => InvocationBuilder.Invoke(SystemLibrary.Subtract, lhs, rhs),
                "&" => InvocationBuilder.Invoke(SystemLibrary.Concatenate, lhs, rhs),
                _   => throw new InvalidOperationException($"Parser returned unknown token '{@operator}' in addition expression."),
            };

            // & treats a null operand as the empty string: each operand of the Concatenate is wrapped in Coalesce(X, '').
            if (@operator == "&" && invocation is Concatenate { operand: { } operands })
            {
                for (var i = 0; i < operands.Length; i++)
                    operands[i] = InvocationBuilder.Invoke(SystemLibrary.Coalesce, operands[i], ElmFactory.Literal(string.Empty))
                        .WithId()
                        .WithLocator(operands[i].locator);
            }

            if (@operator == "+" && IsDateWithTimeUnitQuantity(lhs, rhs))
                invocation.AddError(
                    "Adding a time-based quantity to a Date value is not allowed by the CQL specification. " +
                    "Use a date-based unit (years, months, weeks, or days), or convert the Date to a DateTime first using ToDateTime().");

            return invocation
                .WithId()
                .WithLocator(context.Locator());
        }

        private static bool IsDateWithTimeUnitQuantity(Expression lhs, Expression rhs) =>
            lhs.resultTypeSpecifier == SystemTypes.DateType
            && rhs is Quantity { unit: { } unit }
            && unit is "h" or "hour" or "hours"
                or "min" or "minute" or "minutes"
                or "s" or "second" or "seconds"
                or "ms" or "millisecond" or "milliseconds";

        //    | 'difference' 'in' pluralDateTimePrecision 'between' expressionTerm 'and' expressionTerm       #differenceBetweenExpression
        public override Expression VisitDifferenceBetweenExpression([NotNull] cqlParser.DifferenceBetweenExpressionContext context) =>
            VisitBinaryWithPrecision(SystemLibrary.DifferenceBetween, context, context.pluralDateTimePrecision(), context.expressionTerm());

        //     | ('duration' 'in')? pluralDateTimePrecision 'between' expressionTerm 'and' expressionTerm      #durationBetweenExpression
        public override Expression VisitDurationBetweenExpression([NotNull] cqlParser.DurationBetweenExpressionContext context) =>
            VisitBinaryWithPrecision(SystemLibrary.DurationBetween, context, context.pluralDateTimePrecision(), context.expressionTerm());


        // | 'duration' 'in' pluralDateTimePrecision 'of' expressionTerm                   #durationExpressionTerm
        public override Expression VisitDurationExpressionTerm([NotNull] cqlParser.DurationExpressionTermContext context) =>
             handleDurationDifference(context.pluralDateTimePrecision(), context.expressionTerm(), SystemLibrary.DurationBetween)
                .WithLocator(context.Locator());

        // | 'difference' 'in' pluralDateTimePrecision 'of' expressionTerm                   #durationExpressionTerm
        public override Expression VisitDifferenceExpressionTerm([NotNull] cqlParser.DifferenceExpressionTermContext context) =>
             handleDurationDifference(context.pluralDateTimePrecision(), context.expressionTerm(), SystemLibrary.DifferenceBetween)
                .WithLocator(context.Locator());

        private Expression handleDurationDifference(cqlParser.PluralDateTimePrecisionContext precisionContext, cqlParser.ExpressionTermContext expressionTerms, OverloadedFunctionDef systemFunction)
        {
            var precision = Precision(precisionContext);
            var operand = Visit(expressionTerms);
            Expression lhs, rhs;
            if (operand.resultTypeSpecifier is IntervalTypeSpecifier { })
            {
                lhs = InvocationBuilder.Invoke(SystemLibrary.Start, operand);
                rhs = InvocationBuilder.Invoke(SystemLibrary.End, operand);
            }
            else
            {
                // this will result in an error condition
                lhs = operand;
                rhs = operand;
            }
            var expression = precision switch
            {
                { } => InvocationBuilder.Invoke(systemFunction, lhs, rhs, precision),
                _   => InvocationBuilder.Invoke(systemFunction, lhs, rhs),
            };
            return expression
                .WithId();
               
        }




        // | expression ('=' | '!=' | '~' | '!~') expression                                               #equalityExpression
        public override Expression VisitEqualityExpression([NotNull] cqlParser.EqualityExpressionContext context)
        {
            var expressions = context.expression();
            var lhs = Visit(expressions[0]);
            var @operator = context.GetChild(1).GetText();
            var rhs = Visit(expressions[1]);

            var expression = @operator switch
            {
                "="  => InvocationBuilder.Invoke(SystemLibrary.Equal, lhs, rhs),
                "!=" => InvocationBuilder.Invoke(SystemLibrary.NotEqual, lhs, rhs),
                "~"  => InvocationBuilder.Invoke(SystemLibrary.Equivalent, lhs, rhs),
                "!~" => NotEquivalent(lhs, rhs),
                _    => throw new InvalidOperationException($"Parser returned unknown token '{@operator}' in equality expression.")
            };
            return expression
                .WithId()
                .WithLocator(context.Locator());

            Expression NotEquivalent(Expression lhs, Expression rhs)
            {
                var equivalent = InvocationBuilder.Invoke(SystemLibrary.Equivalent, lhs, rhs);
                var not = InvocationBuilder.Invoke(SystemLibrary.Not, equivalent);
                return not;
            }
        }

        //  expression 'implies' expression                                                               #impliesExpression
        public override Expression VisitImpliesExpression([NotNull] cqlParser.ImpliesExpressionContext context)
        {
            var expressions = context.expression();
            var lhs = Visit(expressions[0]);
            var rhs = Visit(expressions[1]);

            return InvocationBuilder.Invoke(SystemLibrary.Implies, lhs, rhs)
                                    .WithId()
                                    .WithLocator(context.Locator());
        }

        //    | expression ('<=' | '<' | '>' | '>=') expression                                               #inequalityExpression
        public override Expression VisitInequalityExpression([NotNull] cqlParser.InequalityExpressionContext context)
        {
            var expressions = context.expression();
            var lhs = Visit(expressions[0]);
            var @operator = context.GetChild(1).GetText();
            var rhs = Visit(expressions[1]);

            Expression result = @operator switch
            {
                ">"  => InvocationBuilder.Invoke(SystemLibrary.Greater, lhs, rhs),
                ">=" => InvocationBuilder.Invoke(SystemLibrary.GreaterOrEqual, lhs, rhs),
                "<"  => InvocationBuilder.Invoke(SystemLibrary.Less, lhs, rhs),
                "<=" => InvocationBuilder.Invoke(SystemLibrary.LessOrEqual, lhs, rhs),
                _    => throw new InvalidOperationException($"Parser returned unknown token '{@operator}' in inequality expression."),
            };

            return result
                .WithId()
                .WithLocator(context.Locator());
        }

        // | expressionTerm ('*' | '/' | 'div' | 'mod') expressionTerm                     #multiplicationExpressionTerm
        public override Expression VisitMultiplicationExpressionTerm([NotNull] cqlParser.MultiplicationExpressionTermContext context)
        {
            var expressionTerms = context.expressionTerm();
            var lhs = Visit(expressionTerms[0]);
            var @operator = context.GetChild(1).GetText();
            var rhs = Visit(expressionTerms[1]);

            var expression = @operator switch
            {
                "*"   => InvocationBuilder.Invoke(SystemLibrary.Multiply, lhs, rhs),
                "/"   => InvocationBuilder.Invoke(SystemLibrary.Divide, lhs, rhs),
                "div" => InvocationBuilder.Invoke(SystemLibrary.TruncatedDivide, lhs, rhs),
                "mod" => InvocationBuilder.Invoke(SystemLibrary.Modulo, lhs, rhs),
                _     => throw new InvalidOperationException($"Parser returned unknown token '{@operator}' in multiplication expression.")
            };
            return expression
                .WithId()
                .WithLocator(context.Locator());

        }

        //     | expression ('or' | 'xor') expression                                                          #orExpression
        public override Expression VisitOrExpression([NotNull] cqlParser.OrExpressionContext context)
        {
            var expressions = context.expression();
            var lhs = Visit(expressions[0]);
            var @operator = context.GetChild(1)!.GetText();
            var rhs = Visit(expressions[1]);

            Expression result = @operator switch
            {
                "or"  => InvocationBuilder.Invoke(SystemLibrary.Or, lhs, rhs),
                "xor" => InvocationBuilder.Invoke(SystemLibrary.Xor, lhs, rhs),
                _     => throw new InvalidOperationException($"Parser returned unknown token '{@operator}' in (x)or expression.")
            };

            return result
                .WithId()
                .WithLocator(context.Locator());
        }

        //| expressionTerm '^' expressionTerm                                             #powerExpressionTerm
        public override Expression VisitPowerExpressionTerm([NotNull] cqlParser.PowerExpressionTermContext context)
        {
            var terms = context.expressionTerm();
            var lhs = Visit(terms[0]);
            var rhs = Visit(terms[1]);

            return InvocationBuilder.Invoke(SystemLibrary.Power, lhs, rhs)
                                    .WithId()
                                    .WithLocator(context.Locator());
        }

        public override Expression VisitIndexedExpressionTerm([NotNull] cqlParser.IndexedExpressionTermContext context)
        {
            var term = Visit(context.expressionTerm());
            var index = Visit(context.expression());
            var indexer = new Indexer
            {
                operand = new[] { term, index }
            };
            TypeSpecifier type;
            if (term.resultTypeSpecifier is ListTypeSpecifier listType)
                type = listType.elementType;
            else if (term.resultTypeSpecifier is NamedTypeSpecifier namedType)
            {
                if (namedType == SystemTypes.StringType)
                    type = SystemTypes.StringType;
                else
                {
                    indexer.AddError($"Unable to index type {namedType.name}");
                    type = SystemTypes.AnyType;
                }
            }
            else
            {
                indexer.AddError($"Unable to index type {term.resultTypeSpecifier}");
                type = SystemTypes.AnyType;
            }
            return indexer
                .WithLocator(context.Locator())
                .WithResultType(type);
        }

        // expression('in' | 'contains') dateTimePrecisionSpecifier? expression
        public override Expression VisitMembershipExpression([NotNull] cqlParser.MembershipExpressionContext context)
        {
            var terms = context.expression();
            var lhs = Visit(terms[0]);
            var rhs = Visit(terms[1]);

            // The precision goes to the interval overloads; the list overloads take none.
            var precision = Precision(context.dateTimePrecisionSpecifier());
            var args = precision is null ? new Expression[] { lhs, rhs } : new Expression[] { lhs, rhs, precision };
            Expression expression;
            if (context.GetChild(1).GetText() == "in")
            {
                if (rhs.resultTypeSpecifier == SystemTypes.ValueSetType)
                {
                    return lhs.resultTypeSpecifier switch
                    {
                        ListTypeSpecifier => InvocationBuilder.Invoke(SystemLibrary.AnyInValueSet, lhs, rhs),
                        _                 => InvocationBuilder.Invoke(SystemLibrary.InValueSet, lhs, rhs),
                    };
                }
                else
                {
                    var match = MatchMembership(SystemLibrary.In, args);
                    if (match.Compatible)
                        expression = InvocationBuilder.Invoke(match);
                    else
                        expression = UnresolvedMembership(new In(), match, lhs, rhs, precision,
                            () => IntervalInIntervalError(args, context.dateTimePrecisionSpecifier()));
                }
            }
            else
            {
                var match = InvocationBuilder.MatchSignature(SystemLibrary.Contains, args);
                // The list overload takes no precision; a list with one, or a point promoted to one, is read as list
                // membership without it.
                if (!match.Compatible && !match.IsAmbiguous && precision is not null
                    && InvocationBuilder.MatchSignature(SystemLibrary.Contains, lhs, rhs) is { Compatible: true } listMatch)
                    match = listMatch;
                match = PreferInterval(match, SystemLibrary.Contains, elementIndex: 1, args);
                if (match.Compatible)
                    expression = InvocationBuilder.Invoke(match);
                else
                    expression = UnresolvedMembership(new Contains(), match, lhs, rhs, precision,
                        () => IntervalContainsIntervalError(args, context.dateTimePrecisionSpecifier()));
            }
            return expression
                .WithId()
                .WithLocator(context.Locator());

        }

        // An ambiguous match is reported as ambiguous, naming the overloads that tie; any other as a call that does not
        // resolve, worded by unresolvedError where that gives a message. An operand left without a type because of its
        // own error already has that error, so none is added. The error names the precision, where one is written, as for
        // the other timing phrases.
        private Expression UnresolvedMembership(BinaryExpression membership, SignatureMatchResult match, Expression lhs, Expression rhs,
            Expression? precision = null, Func<string?>? unresolvedError = null)
        {
            membership.operand = [lhs, rhs];
            if (!IsUntypedWithError(lhs) && !IsUntypedWithError(rhs))
                membership.AddError(match.IsAmbiguous && match.Error() is { } ambiguity
                    ? ambiguity
                    : unresolvedError?.Invoke()
                      ?? MessagingProvider.CouldNotResolveFunction(match.Function.Name, precision is null ? [lhs, rhs] : new[] { lhs, rhs, precision }));
            return membership.WithResultType(SystemTypes.BooleanType);
        }

        // The error on an interval on the left of in, with an interval on the right: it suggests included in, with the
        // precision written, which tests whether the left interval lies within the right one. Null for other operands.
        private string? IntervalInIntervalError(Expression[] args, cqlParser.DateTimePrecisionSpecifierContext? precision)
        {
            if (!ReadsLeftAsInterval(args)
                || !IsIntervalOperand(args[1].resultTypeSpecifier, choice: true)
                || !InvocationBuilder.MatchSignature(SystemLibrary.IncludedIn, args).Compatible)
                return null;
            return MessagingProvider.IntervalInIntervalSuggestsIncludedIn(WithPrecision("included in", precision), args[0], args[1]);
        }

        // The phrase to suggest, followed by the precision the author wrote, as in included in day of.
        private static string WithPrecision(string phrase, cqlParser.DateTimePrecisionSpecifierContext? precision) =>
            precision is null ? phrase : $"{phrase} {precision.dateTimePrecision().GetText()} of";

        // The error on an interval on the left of contains, with an interval on the right: it suggests includes, with the
        // precision written, which tests whether the right interval lies within the left one. Null for other operands, and
        // where includes would itself take the left interval as a list that contains the right one.
        private string? IntervalContainsIntervalError(Expression[] args, cqlParser.DateTimePrecisionSpecifierContext? precision)
        {
            if (!IsIntervalOperand(args[0].resultTypeSpecifier, choice: true) || !IsIntervalOperand(args[1].resultTypeSpecifier, choice: true)
                || InvocationBuilder.MatchSignature(SystemLibrary.Includes, args) is not { Compatible: true } includes
                || includes.Arguments[1].Result.resultTypeSpecifier is not IntervalTypeSpecifier)
                return null;
            return MessagingProvider.IntervalContainsIntervalSuggestsIncludes(WithPrecision("includes", precision), args[0], args[1]);
        }

        // The match of in, or of a timing phrase that tests for membership (In or ProperIn), that does not take an
        // interval as a list. An untyped null is a point, typed by the point type of the interval; where that is Any,
        // neither operand is cast.
        private SignatureMatchResult MatchMembership(OverloadedFunctionDef function, params Expression[] args) =>
            AnyIntervalOverload(function, args) is { } overload
                ? InvocationBuilder.MatchSignature(overload, args)
                : PreferInterval(InvocationBuilder.MatchSignature(function, args), function, elementIndex: 0, args);

        // The overload of in or properly in for an operand of type Any, such as null, and an interval of Any; else null. Properly in
        // with a precision has none, so it is left to the overloads per point type, which are ambiguous.
        private static SystemFunction? AnyIntervalOverload(OverloadedFunctionDef function, Expression[] args) =>
            args[0].resultTypeSpecifier != SystemTypes.AnyType || args[1].resultTypeSpecifier != SystemTypes.AnyType.ToIntervalType() ? null
            : function == SystemLibrary.In ? SystemLibrary.InAnyInterval
            : function == SystemLibrary.ProperIn && args.Length == 2 ? SystemLibrary.ProperInAnyInterval
            : null;

        // The match itself, or the match of the interval overloads alone where that goes first. The element is the left
        // operand of in, the right operand of contains, at elementIndex. The interval overloads compare the point
        // alternatives of a choice with the interval, and do not take an interval as a point. They go first:
        // - when the match promotes an interval to a list;
        // - when both operands are choices and the match takes a list alternative of the one that holds the elements,
        //   while an interval alternative of it fits at no higher cost, for either operand: an interval goes before a list.
        //   The total cost does not tell, because the list overload binds its element type to the choice and leaves the
        //   element uncast.
        private SignatureMatchResult PreferInterval(SignatureMatchResult match, OverloadedFunctionDef function, int elementIndex, Expression[] args)
        {
            var otherIndex = 1 - elementIndex;
            if (!match.Compatible)
                return match;
            if (PromotesIntervalToList(args, elementIndex, match))
                return intervalMatch();
            return args[elementIndex].resultTypeSpecifier is ChoiceTypeSpecifier
                   && args[otherIndex].resultTypeSpecifier is ChoiceTypeSpecifier
                   && match.Arguments[otherIndex].Result.resultTypeSpecifier is ListTypeSpecifier
                   && intervalMatch() is { Compatible: true } interval
                   && interval.Arguments[otherIndex].Score <= match.Arguments[otherIndex].Score
                   && !FitsListBetter(args[elementIndex].resultTypeSpecifier, args[otherIndex].resultTypeSpecifier, interval.Arguments[otherIndex].Result.resultTypeSpecifier)
                ? interval
                : match;

            SignatureMatchResult intervalMatch() => InvocationBuilder.MatchSignature(IntervalOverloads(function, otherIndex), args);
        }

        // Whether the choice element fits the elements of a list alternative of the choice container at a lower cost than the
        // points of interval: Date fits List<Date> better than Interval<DateTime>. The cost is that of the alternative that
        // fits best. A list of a choice that has all the alternatives of the element fits better than any interval, since
        // it takes the element as it is, where the interval takes only one alternative.
        private bool FitsListBetter(TypeSpecifier element, TypeSpecifier container, TypeSpecifier interval)
        {
            if (element is not ChoiceTypeSpecifier elementChoice || container is not ChoiceTypeSpecifier containerChoice
                || interval is not IntervalTypeSpecifier { pointType: { } pointType })
                return false;
            var alternatives = ElmFactory.FlattenChoice(elementChoice).ToArray();
            return ElmFactory.FlattenChoice(containerChoice)
                .OfType<ListTypeSpecifier>()
                .Any(list => takesElement(list.elementType) || lowestCost(list.elementType) < lowestCost(pointType));

            bool takesElement(TypeSpecifier to) =>
                to is ChoiceTypeSpecifier toChoice && !alternatives.Except(ElmFactory.FlattenChoice(toChoice)).Any();

            CoercionCost lowestCost(TypeSpecifier to) =>
                alternatives.Min(alternative => CoercionProvider.GetCoercionCost(alternative, to));
        }

        // The overloads of a function that take an interval at operandIndex.
        private static OverloadedFunctionDef IntervalOverloads(OverloadedFunctionDef function, int operandIndex) =>
            OverloadedFunctionDef.Create(function.Functions
                .Where(overload => overload.Operands.ElementAt(operandIndex).operandTypeSpecifier is IntervalTypeSpecifier)
                .ToArray());

        // Whether included in, during and within read the left operand, with an interval on the right, as an interval.
        private bool ReadsLeftAsInterval(Expression[] args, bool pointFirst = false) =>
            IsIntervalOperand(args[0].resultTypeSpecifier, choice: false) || ReadsChoiceAsInterval(args, pointFirst);

        // Whether included in, during and within read a choice on the left, with an interval on the right, as an
        // interval: when only an interval alternative fits, or when one fits at a lower cost than any point alternative,
        // as in a choice of Date and Interval<DateTime> with an Interval<DateTime>, where the Date needs a conversion.
        // With pointFirst, as for within, which is defined for a point, any point alternative that fits goes first.
        // Otherwise the choice is read as a point, and the alternatives it is not cast to or converted from are left out:
        // a value of one of them, such as the Period of a FHIR Observation.effective, gives null.
        private bool ReadsChoiceAsInterval(Expression[] args, bool pointFirst)
        {
            if (args[0].resultTypeSpecifier is not ChoiceTypeSpecifier || !IsIntervalOperand(args[1].resultTypeSpecifier, choice: true))
                return false;
            var point = InvocationBuilder.MatchSignature(IntervalOverloads(SystemLibrary.In, 1), args);
            if (point.IsAmbiguous || pointFirst && point.Compatible)
                return false;
            var interval = InvocationBuilder.MatchSignature(IntervalOverloads(SystemLibrary.IncludedIn, 1), args);
            return point.Compatible
                ? interval.Compatible && interval.TotalCost < point.TotalCost
                : interval.Compatible || interval.IsAmbiguous;
        }

        // Whether the match of in or contains takes an interval as an element of the other operand promoted to a list.
        // It is never read so. A System interval does not bind the element type of the list overload, but a model value
        // that converts to an interval, such as a FHIR Period, does, and so does an interval cast to a choice on the list
        // side. A choice as the element binds it too, and counts when the promoted value can be an interval; a promoted
        // choice that is cast to a point alternative, as in a choice of String and Code in Observation.value, cannot. The
        // element operand counts as it is written, and a list in its place that the match demotes by its elements as
        // written. A list on the list side, or a null cast to one, is no promotion and stays list membership.
        private bool PromotesIntervalToList(Expression[] args, int elementIndex, SignatureMatchResult match)
        {
            if (match.Arguments[1 - elementIndex].Cost != CoercionCost.ListPromotion)
                return false;
            var element = args[elementIndex].resultTypeSpecifier;
            if (match.Arguments[elementIndex].Cost == CoercionCost.ListDemotion)
                element = InnermostElement(element);
            return IsIntervalOperand(element, choice: false)
                   || element is ChoiceTypeSpecifier
                   && IsIntervalOperand(args[1 - elementIndex].resultTypeSpecifier, choice: true)
                   && HoldsInterval(match.Arguments[1 - elementIndex]);
        }

        // Whether the elements of an operand that was converted to a list can be intervals.
        private bool HoldsInterval(CoercionResult<Expression> list) =>
            IsIntervalOperand(InnermostElement(list.Result.resultTypeSpecifier), choice: true);

        // The element type of a list, of the innermost list for a nested one; any other type itself.
        private static TypeSpecifier? InnermostElement(TypeSpecifier? type) =>
            type is ListTypeSpecifier list ? InnermostElement(list.elementType) : type;

        // An operand of in or contains is an interval when it is one or is a model value, such as a FHIR Period, that
        // converts to one; a list or a null is not, though included in would demote or cast it. On the right, a choice
        // with such an alternative is one too, as included in takes it; on the left, ReadsChoiceAsInterval tells whether
        // included in takes it so. For contains the sides swap.
        private bool IsIntervalOperand(TypeSpecifier? type, bool choice) => type switch
        {
            IntervalTypeSpecifier => true,
            ChoiceTypeSpecifier choiceType => choice && (choiceType.choice ?? []).Any(alternative => IsIntervalOperand(alternative, choice)),
            { } other => ConvertsToInterval(other),
            null => false,
        };

        // expression ('|' | 'union' | 'intersect' | 'except') expression 
        public override Expression VisitInFixSetExpression([NotNull] cqlParser.InFixSetExpressionContext context)
        {
            var expressions = context.expression();
            var left = Visit(expressions[0]);
            var right = Visit(expressions[1]);
            var writtenName = context.GetChild(1).GetText();
            var function = writtenName switch
            {
                "|" or "union" => SystemLibrary.Union,
                "except" => SystemLibrary.Except,
                "intersect" => SystemLibrary.Intersect,
                _ => throw new InvalidOperationException($"Expectiong an infix set operator; found {writtenName}")
            };
            return setOperation(function, writtenName, left, right, context.Locator(), calledAs: null);
        }

        // The set operator union, intersect or except over two operands, as the infix operators, the FHIRPath methods and
        // the functions Union, Intersect and Except that stand for them translate it. The warnings name the operator as
        // the author wrote it, writtenName: exclude for the method that stands for except, Intersect for the function.
        // So does the error of a method or function call that does not resolve, calledAs; that of an infix operator, for
        // which calledAs is null, names the operator, as for any other infix operator.
        private Expression setOperation(OverloadedFunctionDef function, string writtenName, Expression left, Expression right, string locator,
            string? calledAs)
        {
            // Lists of different element types are both cast to a list of the choice of their element types, as the
            // reference translator does, so that the operator applies to them.
            var choice = CoercionProvider.FindSetOperandChoice(left.resultTypeSpecifier, right.resultTypeSpecifier);
            var result = InvocationBuilder.Invoke(function, calledAs,
                    [choice is null ? left : castTo(left, choice),
                     choice is null ? right : castTo(right, choice)])
                .WithId()
                .WithLocator(locator);
            if (choice is null)
                return result;

            // The spec narrows the result of intersect to the alternatives both operands have, and the result of except
            // to the element type of its left operand; union keeps the choice of all of them. The narrowing casts each
            // element, as any list conversion does.
            var leftElementType = ((ListTypeSpecifier)left.resultTypeSpecifier).elementType;
            var rightElementType = ((ListTypeSpecifier)right.resultTypeSpecifier).elementType;
            TypeSpecifier? resultElementType = null;
            if (function != SystemLibrary.Union)
            {
                var intersectElementType = CoercionProvider.FindIntersectElementType(leftElementType, rightElementType, out var noValuesInCommon);
                resultElementType = function == SystemLibrary.Intersect ? intersectElementType : leftElementType;
                // When no value of one operand can equal one of the other, the intersect holds at most a null element and
                // the except removes nothing but null elements, which the author is unlikely to have meant. The ELM stays
                // as it is.
                if (noValuesInCommon)
                    result.AddError(function == SystemLibrary.Intersect
                            ? MessagingProvider.IntersectIsAlwaysEmpty(writtenName, leftElementType, rightElementType)
                            : MessagingProvider.ExceptRemovesNothing(writtenName, leftElementType, rightElementType),
                        ErrorType.semantic, ErrorSeverity.warning);
            }
            return resultElementType is null || resultElementType == choice
                ? result
                : CoercionProvider.Coerce(result, resultElementType.ToListType()).Result
                    .WithId()
                    .WithLocator(locator);

            static Expression castTo(Expression operand, ChoiceTypeSpecifier choice)
            {
                var listType = choice.ToListType();
                return new As
                {
                    operand = operand,
                    asTypeSpecifier = listType,
                    locator = operand.locator,
                }.WithResultType(listType);
            }
        }

        //  ('expand' | 'collapse') expression ('per' (dateTimePrecision | expression))?
        public override Expression VisitSetAggregateExpressionTerm([NotNull] cqlParser.SetAggregateExpressionTermContext context)
        {
            var keyword = Keyword.Parse(context.GetChild(0));
            var dtp = context.dateTimePrecision()?.GetText();
            var expressions = context.expression().Select(Visit).ToArray();
            var function = keyword switch
            {
                CqlKeyword.Expand => SystemLibrary.Expand,
                CqlKeyword.Collapse => SystemLibrary.Collapse,
                _ => throw new InvalidOperationException($"Expecting collapse or expand, but found {keyword}")
            };
            var arguments = dtp switch
            {
                { } units                      => [.. expressions, ElmFactory.Quantity(1, units)],
                _ when expressions.Length is 1 => [.. expressions, ElmFactory.Null(SystemTypes.QuantityType)],
                _ when expressions.Length is 2 => expressions,
                _                              => throw new InvalidOperationException($"Expecting 1 or 2 arguments, but found {expressions.Length}")
            };
            return InvocationBuilder.Invoke(function, arguments)
                                    .WithId()
                                    .WithLocator(context.Locator());
        }

    }
}
