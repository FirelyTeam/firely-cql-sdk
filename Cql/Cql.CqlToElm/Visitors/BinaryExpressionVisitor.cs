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
                    var match = InvocationBuilder.MatchSignature(SystemLibrary.In, args);
                    if (match.Compatible && !PromotesIntervalToList(lhs, elementIndex: 0, match))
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
                if (match.Compatible && !PromotesIntervalToList(rhs, elementIndex: 1, match))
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
            if (!IsIntervalOperand(args[0].resultTypeSpecifier, choice: false) || !IsIntervalOperand(args[1].resultTypeSpecifier, choice: true)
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
            if (!IsIntervalOperand(args[0].resultTypeSpecifier, choice: true) || !IsIntervalOperand(args[1].resultTypeSpecifier, choice: false)
                || InvocationBuilder.MatchSignature(SystemLibrary.Includes, args) is not { Compatible: true } includes
                || PromotesIntervalToList(args[1], elementIndex: 1, includes))
                return null;
            return MessagingProvider.IntervalContainsIntervalSuggestsIncludes(WithPrecision("includes", precision), args[0], args[1]);
        }

        // Whether the match of in or contains takes an interval as an element of the other operand promoted to a list:
        // the left operand of in, the right operand of contains, at elementIndex. Neither is ever read so. A System
        // interval does not bind the element type of the list overload, but a model value that converts to an interval,
        // such as a FHIR Period, does, and an interval cast to a choice on the list side does too, so such a match is
        // refused here. The element operand counts as it is written, and a list in its place that the match demotes by
        // its elements as written; a choice there, or a list of choices, does not count. A list on the list side, or a
        // null cast to one, is no promotion and stays list membership.
        private bool PromotesIntervalToList(Expression element, int elementIndex, SignatureMatchResult match) =>
            match.Arguments[1 - elementIndex].Cost == CoercionCost.ListPromotion
            && (IsIntervalOperand(element.resultTypeSpecifier, choice: false)
                || match.Arguments[elementIndex].Cost == CoercionCost.ListDemotion
                   && IsIntervalOperand(InnermostElement(element.resultTypeSpecifier), choice: false));

        // The element type of a list, of the innermost list for a nested one; any other type itself.
        private static TypeSpecifier? InnermostElement(TypeSpecifier? type) =>
            type is ListTypeSpecifier list ? InnermostElement(list.elementType) : type;

        // An operand of in or contains is an interval when it is one or is a model value, such as a FHIR Period, that
        // converts to one; a list or a null is not, though included in would demote or cast it. On the right, a choice
        // with such an alternative is one too, as included in takes it; on the left, included in takes a choice as a
        // point. For contains the sides swap: includes takes such a choice on the left as an interval and on the right
        // as a point.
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
