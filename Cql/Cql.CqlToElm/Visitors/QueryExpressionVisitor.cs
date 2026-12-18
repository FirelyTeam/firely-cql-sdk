/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Grammar;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Visitors
{
    internal partial class ExpressionVisitor
    {
        public override Expression VisitQuery([NotNull] cqlParser.QueryContext context)
        {

            var source = handleSource(context.sourceClause());
            var query = new Query()
            {
                source = source,
            };
            TypeSpecifier returnType;
            using (var scope = LibraryBuilder.EnterScope($"Query {context.Locator()}"))
            {
                var hasDuplicateSourceAlias = false;
                foreach (var qs in source)
                {
                    if (!scope.TryAdd(qs))
                    {
                        query.AddError(MessagingProvider.IdentifierAlreadyInScope(qs.alias));
                        hasDuplicateSourceAlias = true;
                    }
                }
                var hasScalarSource = source.All(s => s.resultTypeSpecifier is not ListTypeSpecifier);
                query.let = handleLetClause(context.letClause(), scope);
                query.relationship = handleRelationship(context.queryInclusionClause());

                if (context.whereClause() is { } whereClause)
                {
                    var where = handleWhere(whereClause);
                    query.where = where;
                }

                if (context.returnClause() is { } returnClause) {
                    var @return = handleReturn(returnClause, hasScalarSource);
                    returnType = @return.resultTypeSpecifier;
                    query.@return = @return;
                }
                else if (context.aggregateClause() is { } aggregateClause)
                {
                    var aggregate = handleAggregate(scope, aggregateClause);
                    returnType = aggregate.resultTypeSpecifier;
                    query.aggregate = aggregate;

                }
                else // neither return nor aggregate specified
                {
                    if (source.Length == 1)
                    {
                        returnType = source[0].resultTypeSpecifier;
                    }
                    else
                    {
                        if (hasDuplicateSourceAlias)
                        {
                            returnType = hasScalarSource
                                ? SystemTypes.AnyType
                                : SystemTypes.AnyType.ToListType();
                        }
                        else
                        {
                            // For multi-source queries, the return type is a tuple of each source's element type
                            var tupleElements = source.Select(s =>
                            {
                                var elementType = s.resultTypeSpecifier is ListTypeSpecifier list
                                    ? list.elementType
                                    : s.resultTypeSpecifier;
                                return new TupleElementDefinition { name = s.alias, elementType = elementType };
                            }).ToArray();
                            var tupleType = new TupleTypeSpecifier { element = tupleElements };
                            returnType = hasScalarSource ? tupleType : tupleType.ToListType();
                        }
                    }
                }
            }
            // sorting operates on the values being returned, and nothing in the main query scope,
            // such as the retrieve aliases, are allowed to be in scope in the sort statement
            query.sort = handleSort(context.sortClause(), returnType);

            if (query.source.Length == 0)
                query.AddError($"At least one source is required for this query");
            return query
                .WithId()
                .WithLocator(context.Locator())
                .WithResultType(returnType);

            LetClause[] handleLetClause(cqlParser.LetClauseContext letClauseContext, ISymbolScope scope)
            {
                if (letClauseContext is not null)
                {
                    var letClauseItems = letClauseContext.letClauseItem();
                    var letClauses = new LetClause[letClauseItems.Length];
                    for(int i = 0; i < letClauseItems.Length; i++)
                    {
                        var item = letClauseItems[i];
                        var expr = Visit(item.expression());
                        var identifier = item.identifier().Parse();
                        var letClause = new LetClause
                        {
                            identifier = identifier,
                            expression = expr,
                        }
                        .WithLocator(item.Locator())
                        .WithResultType(expr.resultTypeSpecifier);
                        if (!scope.TryAdd(letClause))
                        {
                            // TODO: figure out how to handle scope redefinition gracefully
                        }
                        letClauses[i] = letClause;
                    }
                    return letClauses;
                }
                else return Array.Empty<LetClause>();
            }

            AliasedQuerySource[] handleSource(cqlParser.SourceClauseContext sourceClauseCtx) =>
                sourceClauseCtx?.aliasedQuerySource()?
                .Select(handleAliasedQuerySource)
                .ToArray() ?? Array.Empty<AliasedQuerySource>();

            RelationshipClause[] handleRelationship(cqlParser.QueryInclusionClauseContext[] inclusions)
            {
                if (inclusions?.Length == 0)
                    return Array.Empty<RelationshipClause>();
                else
                {
                    var rcs = new RelationshipClause[inclusions!.Length];
                    for (int i = 0; i < inclusions.Length; i++)
                    {
                        var inc = inclusions[i];
                        var withClause = inc.withClause();
                        if (withClause is not null)
                            rcs[i] = handleRelationshipClause(withClause.aliasedQuerySource(), withClause.expression(), withClause.Locator(), isWith: true);
                        else
                        {
                            var withoutClause = inc.withoutClause();
                            if (withoutClause is not null)
                                rcs[i] = handleRelationshipClause(withoutClause.aliasedQuerySource(), withoutClause.expression(), withoutClause.Locator(), isWith: false);
                        }
                    }
                    return rcs;
                }
            }

            RelationshipClause handleRelationshipClause(
                cqlParser.AliasedQuerySourceContext aliasedQuerySourceCtx,
                cqlParser.ExpressionContext expressionCtx,
                string locator,
                bool isWith)
            {
                var aqs = handleAliasedQuerySource(aliasedQuerySourceCtx);
                var scopeName = isWith ? $"With {locator}" : $"Without {locator}";
                using var scope = LibraryBuilder.EnterScope(scopeName);
                if (scope.TryAdd(aqs))
                {
                    var suchThat = Visit(expressionCtx);
                    return (isWith
                        ? (RelationshipClause)new With { alias = aqs.alias, expression = aqs.expression, suchThat = suchThat }
                        : new Without { alias = aqs.alias, expression = aqs.expression, suchThat = suchThat });
                }
                else
                {
                    return (isWith
                        ? (RelationshipClause)new With { alias = aqs.alias, expression = aqs.expression }
                        : new Without { alias = aqs.alias, expression = aqs.expression })
                        .AddError(MessagingProvider.IdentifierAlreadyInScope(aqs.alias));
                }
            }

            SortClause? handleSort(cqlParser.SortClauseContext sortClauseCtx, TypeSpecifier returnType)
            {
                if (sortClauseCtx is null)
                    return null;

                var sortByItemCtx = sortClauseCtx.sortByItem();
                SortByItem[] items;
                if (sortByItemCtx is not null && sortByItemCtx.Length > 0)
                {
                    items = sortClauseCtx.sortByItem()?.Select(ctx =>
                    {
                        using (var scope = LibraryBuilder.EnterScope($"Sort {ctx.Locator()}"))
                        {
                            var thisType = returnType switch
                            {
                                ListTypeSpecifier lt => lt.elementType,
                                _ => returnType
                            };
                            var @this = new IdentifierRef { name = "$this" }.WithResultType(thisType);
                            scope.TryAdd(@this);
                            var termExpression = Visit(ctx.expressionTerm());
                            // An item that is only an element of the sorted value sorts by that column, as the
                            // reference translator writes it; any other item sorts by its expression. A value of a
                            // choice type sorts by the expression, where the reference writes a column, since the
                            // ELM-to-C# backend cannot compile a column over a choice of different types.
                            SortByItem item = termExpression is IdentifierRef { name: not "$this" } column
                                                      && !(column.GetErrors()?.Length > 0)
                                                      && thisType is not ChoiceTypeSpecifier
                                ? new ByColumn { path = column.name }.WithResultType(column.resultTypeSpecifier)
                                : new ByExpression { expression = termExpression };
                            var sd = ctx.sortDirection()?.GetText() ?? "asc";
                            if (Enum.TryParse<SortDirection>(sd, out var direction))
                            {
                                item.direction = direction;
                                item.directionSpecified = true;
                            }
                            else
                                item.AddError($"Sort direction {ctx.sortDirection().GetText()} not recognized");
                            return item
                                .WithLocator(ctx.Locator());
                        }
                    })
                    .ToArray() ?? Array.Empty<SortByItem>();
                }
                else
                {
                    var sortDirectionContext = sortClauseCtx.sortDirection();
                    if (Enum.TryParse<SortDirection>(sortDirectionContext.GetText(), out var direction))
                    {
                        items = new SortByItem[]
                        {
                            new ByDirection { direction = direction, directionSpecified = true }
                                .WithLocator(sortDirectionContext.Locator())
                        };
                    }
                    else items = Array.Empty<SortByItem>();
                }
                var sortClause = new SortClause()
                {
                    by = items,
                };
                return sortClause // sorts don't have result types
                    .WithLocator(sortClauseCtx.Locator());
            }

            ReturnClause handleReturn(cqlParser.ReturnClauseContext returnClauseCtx,
                bool isScalarSource)
            {
                var expression = Visit(returnClauseCtx);
                var rc = new ReturnClause
                {
                    expression = expression,
                };
                // ReturnClause.distinct defaults to true, so only an explicit 'all' has to be carried over.
                if (returnClauseCtx.children.Count > 1 && returnClauseCtx.children[1].GetText() == "all")
                    rc.distinct = false;
                var resultType = isScalarSource
                    ? expression.resultTypeSpecifier
                    : expression.resultTypeSpecifier.ToListType();
                return rc
                    .WithLocator(returnClauseCtx.Locator())
                    .WithResultType(resultType);
            }

            AliasedQuerySource handleAliasedQuerySource(cqlParser.AliasedQuerySourceContext ctx)
            {
                var querySourceCtx = ctx.querySource();

                Expression expression;
                var sourceRetrieve = querySourceCtx.retrieve();

                if (sourceRetrieve is not null)
                    expression = Visit(sourceRetrieve);
                else
                {
                    var sourceExpression = querySourceCtx.expression();
                    if (sourceExpression is not null)
                        expression = Visit(sourceExpression);
                    else
                    {
                        expression = Visit(querySourceCtx.qualifiedIdentifierExpression());
                    }
                }
                var source = new AliasedQuerySource()
                {
                    expression = expression,
                    alias = ctx.alias().identifier().Parse(),
                };
                // A source that could not be resolved carries its error and no result type; it takes a
                // list of Any so that translation continues far enough to report that error.
                if (expression.resultTypeSpecifier is null
                    && !expression.GetErrors().Any(e => e.errorSeverity == ErrorSeverity.error))
                    throw new InvalidOperationException($"Expression has a null result type specifier");
                return source
                    .WithLocator(ctx.Locator())
                    .WithResultType(expression.resultTypeSpecifier ?? SystemTypes.AnyType.ToListType());
            }

            AggregateClause handleAggregate(ISymbolScope queryScope, cqlParser.AggregateClauseContext acCtx)
            {
                var aggregate = new AggregateClause();
                var identifier = acCtx.identifier().Parse();
                aggregate.identifier = identifier;
                if (acCtx.children.Count > 1 && acCtx.children[1].GetText() == "distinct")
                    aggregate.distinct = true;

                var let = new LetClause {  identifier = identifier };
                if (acCtx.startingClause() is { } startingCtx)
                {
                    Expression starting;
                    if (startingCtx.simpleLiteral() is { } sl)
                        starting = Visit(sl);
                    else if (startingCtx.quantity() is { } quantity)
                    {
                        starting = ParseQuantity(quantity);
                    }
                    else if (startingCtx.expression() is { } expr)
                        starting = Visit(expr);
                    else
                        starting = new Null()
                            .WithResultType(SystemTypes.AnyType)
                            .AddError($"Starting clause '{startingCtx.GetText()}' must have a simple literal, a quantity or an expression.")
                            .WithLocator(startingCtx.Locator());

                    aggregate.starting = starting;
                    let.expression = starting;
                    let.WithResultType(starting.resultTypeSpecifier);
                }
                else
                {
                    let.expression = new Null().WithResultType(SystemTypes.AnyType);
                    let.WithResultType(SystemTypes.AnyType);
                }

                using (var aggregateScope = queryScope.EnterScope($"Aggregate Clause {acCtx.Locator()}"))
                {
                    aggregateScope.TryAdd(let);
                    aggregate.expression = Visit(acCtx.expression());
                }

                return aggregate
                    .WithLocator(acCtx.Locator())
                    .WithResultType(aggregate.expression.resultTypeSpecifier);
            }

            Expression handleWhere(cqlParser.WhereClauseContext whereClauseCtx)
            {
                var expression = Visit(whereClauseCtx);
                return expression
                       .WithLocator(whereClauseCtx.Locator())
                       .WithResultType(expression.resultTypeSpecifier);
            }
        }
    }
}
