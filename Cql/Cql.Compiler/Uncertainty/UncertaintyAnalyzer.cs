/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Compiler.Uncertainty;

using Hl7.Cql.Elm;

/// <summary>The values that are an uncertainty to begin with; every other one follows from them.</summary>
[Flags]
internal enum UncertaintySources
{
    None = 0,

    /// <summary>The result of a duration, difference or age calculation.</summary>
    Calculations = 1,

    /// <summary>A parameter with a type that leaves open what it holds, which a host can give an uncertainty.</summary>
    Parameters = 2,
}

/// <summary>
/// Finds which values in a library can hold an uncertainty (<see cref="UncertaintyShape"/>), following them through
/// operators, definitions, functions and queries, also across libraries. <see cref="UncertaintyOperators"/> has the
/// rule of every operator; this class has the rules that depend on a scope, a definition or a type.
/// </summary>
/// <remarks>
/// A definition can use one that comes later in the library, and a function can call itself. The statements are
/// therefore visited until no definition's shape changes. Shapes only grow, and are bounded in depth, so that ends.
/// The analysis never fails on ELM it cannot follow: a reference that does not resolve has no shape, and the
/// translation of the element reports the error.
/// </remarks>
internal sealed class UncertaintyAnalyzer
{
    private const string This = "$this";

    private readonly Library _library;
    private readonly Func<string, LibraryUncertaintyShapes?> _shapesOfLibrary;
    private readonly UncertaintySources _sources;
    private readonly LibraryUncertaintyShapes _shapes;

    private ImmutableDictionary<string, UncertaintyShape?> _operands = NoOperands;
    private bool _lifted;

    private static readonly ImmutableDictionary<string, UncertaintyShape?> NoOperands =
        ImmutableDictionary.Create<string, UncertaintyShape?>(StringComparer.Ordinal);

    private UncertaintyAnalyzer(Library library, Func<string, LibraryUncertaintyShapes?> shapesOfLibrary, UncertaintySources sources)
    {
        _library = library;
        _shapesOfLibrary = shapesOfLibrary;
        _sources = sources;
        _shapes = new LibraryUncertaintyShapes(library);
    }

    /// <summary>Finds the shapes in <paramref name="library"/>.</summary>
    /// <param name="library">The library.</param>
    /// <param name="shapesOfLibrary">Gives the shapes of an included library by its versioned identifier.</param>
    /// <param name="sources">The values that are an uncertainty to begin with.</param>
    public static LibraryUncertaintyShapes Analyze(
        Library library,
        Func<string, LibraryUncertaintyShapes?> shapesOfLibrary,
        UncertaintySources sources)
    {
        var analyzer = new UncertaintyAnalyzer(library, shapesOfLibrary, sources);
        while (analyzer.VisitDefinitions())
        {
        }

        return analyzer._shapes;
    }

    /// <summary>Visits every definition once; true when the shape of one of them changed.</summary>
    private bool VisitDefinitions()
    {
        var changed = false;

        foreach (var parameter in _library.parameters ?? [])
            Visit(parameter.@default, null);

        foreach (var definition in _library.statements ?? [])
        {
            changed |= VisitDefinition(definition);

            // Without a source, no call passes an uncertainty.
            if (_sources is UncertaintySources.None || definition is not FunctionDef function || !LibraryUncertaintyShapes.IsLiftable(function))
                continue;

            _lifted = true;
            _operands = NoOperands.SetItems(function.Operands.Select(
                operand => KeyValuePair.Create(operand.name ?? "", UncertaintyShape.Lift(operand.GetTypeSpecifier()))));
            changed |= VisitDefinition(function);
            _lifted = false;
            _operands = NoOperands;
        }

        return changed;
    }

    private bool VisitDefinition(ExpressionDef definition)
    {
        var changed = Record(definition, UncertaintyShape.Conform(Visit(definition.expression, null), definition.GetTypeSpecifier()));
        return RecordUnknown(definition, CanBeUnknown(definition.expression)) || changed;
    }

    private bool Record(Element element, UncertaintyShape? shape) => _shapes.Add(element, _lifted, shape);

    private bool RecordUnknown(Element element, bool canBeUnknown) => canBeUnknown && _shapes.AddUnknown(element, _lifted);

    private bool CanBeUnknown(Element? element) => element is not null && _shapes.CanBeUnknown(element, _lifted);

    private bool AnyCanBeUnknown(IEnumerable<Element?>? elements) => elements?.Any(CanBeUnknown) is true;

    private UncertaintyShape? Visit(Expression? expression, Scope? scope)
    {
        if (expression is null)
            return null;

        var rule = UncertaintyOperators.RuleFor(expression);
        var shape = expression switch
        {
            Query query            => VisitQuery(query, scope),
            FunctionRef call       => VisitFunctionRef(call, scope),
            ExpressionRef reference => VisitExpressionRef(reference),
            OperandRef operand     => _operands.GetValueOrDefault(operand.name ?? ""),
            AliasRef alias         => Scope.Find(scope, alias.name)?.Shape,
            QueryLetRef let        => Scope.Find(scope, let.name)?.Shape,
            IdentifierRef name     => VisitIdentifierRef(name, scope),
            Property property      => VisitProperty(property, scope),
            Tuple tuple            => UncertaintyShape.TupleOf(
                (tuple.element ?? []).Select(element => (element.name ?? "", Visit(element.value, scope)))),
            Case @case             => VisitCase(@case, scope),
            Coalesce coalesce      => VisitCoalesce(coalesce, scope),
            ParameterRef           => VisitParameterRef(expression),
            _ when rule is null    => null,
            _                      => VisitOperator(expression, rule, scope),
        };

        shape = UncertaintyShape.Conform(shape, TypeOf(expression));
        Record(expression, shape);
        RecordUnknown(expression, CanBeUnknown(expression, rule, scope));
        return shape;
    }

    /// <summary>
    /// Whether the value of <paramref name="expression"/>, whose operands have been visited, can be null because an
    /// uncertainty in it is more than one value. A Boolean is not followed: a comparison has null as its own answer
    /// for an uncertainty, and the operators of logic have a meaning for that.
    /// </summary>
    private bool CanBeUnknown(Expression expression, OperatorRule? rule, Scope? scope)
    {
        if (TypeOf(expression) == SystemTypes.BooleanType)
            return false;

        switch (expression)
        {
            case Query { aggregate: { } aggregate }:
                return CanBeUnknown(aggregate);

            case Query { @return: { } @return }:
                return CanBeUnknown(@return.expression);

            case Query query:
                return AnyCanBeUnknown(query.source);

            case FunctionRef call:
                return AnyCanBeUnknown(call.operand)
                       || (_shapes.CallOf(call, _lifted) is { } callee && callee.Library.CanBeUnknown(callee.Function, callee.Lifted))
                       || (_shapes.CallOf(call, _lifted) is not { Lifted: true } && call.operand?.Any(operand => _shapes.ShapeOf(operand, _lifted) is not null) is true);

            case ExpressionRef reference:
                return ShapesFor(reference.libraryName) is { } shapes
                       && shapes.ExpressionsNamed(reference.name).Any(definition => shapes.CanBeUnknown(definition));

            case AliasRef { name: var name }:
                return Scope.Find(scope, name)?.CanBeUnknown is true;

            case QueryLetRef { name: var name }:
                return Scope.Find(scope, name)?.CanBeUnknown is true;

            case IdentifierRef { name: var name }:
                return (Scope.Find(scope, name) ?? Scope.Find(scope, This))?.CanBeUnknown is true;

            case Property { scope: { } name } when !string.IsNullOrWhiteSpace(name):
                return Scope.Find(scope, name)?.CanBeUnknown is true;

            case If @if:
                return CanBeUnknown(@if.then) || CanBeUnknown(@if.@else);

            case Case @case:
                return AnyCanBeUnknown(@case.caseItem?.Select(item => item.then)) || CanBeUnknown(@case.@else);
        }

        return rule is not null
               && rule.Operands.Any(operand => operand.Read(expression).Any(
                   value => CanBeUnknown(value)
                            || (value is not null
                                && _shapes.ShapeOf(value, _lifted) is not null
                                && (operand.Use is not OperandUse.Keeps || expression is Modulo or TruncatedDivide or Min or Max))));
    }

    private UncertaintyShape? VisitOperator(Expression expression, OperatorRule rule, Scope? scope)
    {
        UncertaintyShape? kept = null;
        foreach (var operand in rule.Operands)
        {
            foreach (var value in operand.Read(expression))
            {
                var shape = Visit(value, scope);
                if (operand.Use is OperandUse.Keeps)
                    kept = UncertaintyShape.Join(kept, shape);
            }
        }

        return rule.Result switch
        {
            ResultRule.Source   => _sources.HasFlag(UncertaintySources.Calculations) ? UncertaintyShape.Uncertain : null,
            ResultRule.Integer  => kept is null ? null : UncertaintyShape.Uncertain,
            ResultRule.Operands => kept,
            ResultRule.Element  => UncertaintyShape.ElementOf(kept),
            ResultRule.List     => UncertaintyShape.ListOf(kept),
            _                   => null,
        };
    }

    private UncertaintyShape? VisitCase(Case @case, Scope? scope)
    {
        Visit(@case.comparand, scope);

        var shape = Visit(@case.@else, scope);
        foreach (var item in @case.caseItem ?? [])
        {
            Visit(item.when, scope);
            shape = UncertaintyShape.Join(shape, Visit(item.then, scope));
        }

        return shape;
    }

    /// <summary>With one operand, a list, <c>Coalesce</c> gives an element of it; otherwise one of its operands.</summary>
    private UncertaintyShape? VisitCoalesce(Coalesce coalesce, Scope? scope)
    {
        UncertaintyShape? shape = null;
        foreach (var operand in coalesce.operand ?? [])
            shape = UncertaintyShape.Join(shape, Visit(operand, scope));

        return coalesce.operand is [var single] && IsList(single, shape) && TypeOf(coalesce) is not ListTypeSpecifier
            ? UncertaintyShape.ElementOf(shape)
            : shape;
    }

    #region References

    private UncertaintyShape? VisitExpressionRef(ExpressionRef reference)
    {
        if (ShapesFor(reference.libraryName) is not { } shapes)
            return null;

        UncertaintyShape? shape = null;
        foreach (var definition in shapes.ExpressionsNamed(reference.name))
            shape = UncertaintyShape.Join(shape, shapes.ShapeOf(definition));
        return shape;
    }

    private UncertaintyShape? VisitFunctionRef(FunctionRef call, Scope? scope)
    {
        var arguments = (call.operand ?? []).Select(operand => (type: TypeOf(operand), shape: Visit(operand, scope))).ToArray();
        if (ShapesFor(call.libraryName) is not { } shapes)
            return null;

        var signature = call.signature is { } types && types.Length == arguments.Length
            ? types
            : arguments.Select(argument => argument.type).ToArray();

        UncertaintyShape? shape = null;
        var targets = new List<UncertaintyCall>();
        foreach (var function in shapes.FunctionsNamed(call.name, signature))
        {
            var lifted = LibraryUncertaintyShapes.IsLiftable(function)
                         && function.Operands
                                    .Zip(arguments, (operand, argument) => UncertaintyShape.Conform(argument.shape, operand.GetTypeSpecifier()))
                                    .Any(argument => argument is not null);
            var target = new UncertaintyCall(function, shapes, lifted, IsAmbiguous: false);
            targets.Add(target);
            shape = UncertaintyShape.Join(shape, target.Result);
        }

        if (targets.Count > 0)
        {
            var isAmbiguous = targets.Count > 1 && targets.Any(target => target.Lifted || target.Result is not null);
            _shapes.AddCall(call, _lifted, targets[0] with { IsAmbiguous = isAmbiguous });
        }

        return shape;
    }

    /// <summary>
    /// A parameter is one value, except that one whose type leaves open what it holds is a source when
    /// <see cref="CodeBuilderSettings.UncertainParameters"/> is on.
    /// </summary>
    private UncertaintyShape? VisitParameterRef(Expression reference) =>
        _sources.HasFlag(UncertaintySources.Parameters) && Equals(UncertaintyShape.Lift(TypeOf(reference)), UncertaintyShape.Any)
            ? UncertaintyShape.Any
            : null;

    private LibraryUncertaintyShapes? ShapesFor(string? libraryAlias)
    {
        if (libraryAlias is null)
            return _shapes;

        var include = _library.includes?.FirstOrDefault(include => include.libraryName == libraryAlias);
        return include is null ? null : _shapesOfLibrary(include.VersionedLibraryIdentifier);
    }

    /// <summary>A name in the scope, or else an element of <c>$this</c>.</summary>
    private static UncertaintyShape? VisitIdentifierRef(IdentifierRef reference, Scope? scope) =>
        Scope.Find(scope, reference.name) is { } named
            ? named.Shape
            : UncertaintyShape.ReadPath(Scope.Find(scope, This)?.Shape, reference.name ?? "");

    private UncertaintyShape? VisitProperty(Property property, Scope? scope)
    {
        var source = string.IsNullOrWhiteSpace(property.scope)
            ? Visit(property.source, scope)
            : Scope.Find(scope, property.scope)?.Shape;
        return UncertaintyShape.ReadPath(source, property.path ?? "");
    }

    #endregion

    #region Queries

    private UncertaintyShape? VisitQuery(Query query, Scope? scope)
    {
        var isList = false;
        var inner = scope;
        var aliases = new List<(string Name, UncertaintyShape? Shape)>();
        var anyUnknown = false;
        foreach (var source in query.source ?? [])
        {
            var (shape, isListSource) = VisitSource(source, scope);
            isList |= isListSource;
            aliases.Add((source.alias ?? "", shape));
            anyUnknown |= CanBeUnknown(source);
            inner = new Scope(inner, source.alias, shape, CanBeUnknown(source));
        }

        // Without a return clause, a query over several sources returns a tuple with an element for each of them.
        var element = aliases is [var single] ? single.Shape : UncertaintyShape.TupleOf(aliases);
        inner = new Scope(inner, This, element, anyUnknown);

        foreach (var let in query.let ?? [])
        {
            var shape = Visit(let.expression, inner);
            Record(let, shape);
            inner = new Scope(inner, let.identifier, shape, CanBeUnknown(let.expression));
        }

        foreach (var relationship in query.relationship ?? [])
        {
            var (shape, _) = VisitSource(relationship, inner);
            Visit(relationship.suchThat, new Scope(inner, relationship.alias, shape, CanBeUnknown(relationship)));
        }

        Visit(query.@where, inner);

        if (query.@return is { } @return)
        {
            element = Visit(@return.expression, inner);
            Record(@return, element);
        }

        var result = isList ? UncertaintyShape.ListOf(element) : element;
        if (query.aggregate is { } aggregate)
        {
            result = VisitAggregateClause(aggregate, inner);
            element = UncertaintyShape.ElementOf(result);
        }

        foreach (var by in query.sort?.by ?? [])
        {
            if (by is ByExpression byExpression)
                Visit(byExpression.expression, new Scope(inner, This, element, CanBeUnknown: false));
            else if (by is ByColumn byColumn)
                Record(by, UncertaintyShape.ReadPath(element, byColumn.path ?? ""));
        }

        return result;
    }

    private (UncertaintyShape? Element, bool IsList) VisitSource(AliasedQuerySource source, Scope? scope)
    {
        var shape = Visit(source.expression, scope);
        var isList = IsList(source.expression, shape);
        if (isList)
            shape = UncertaintyShape.ElementOf(shape);
        Record(source, shape);
        RecordUnknown(source, CanBeUnknown(source.expression));
        return (shape, isList);
    }

    /// <summary>
    /// The accumulator is the starting value before the first element and the clause's result after each one, so it is
    /// visited until its shape no longer changes.
    /// </summary>
    private UncertaintyShape? VisitAggregateClause(AggregateClause aggregate, Scope? scope)
    {
        var type = aggregate.GetTypeSpecifier() ?? TypeOf(aggregate.expression);
        var accumulator = UncertaintyShape.Conform(Visit(aggregate.starting, scope), type);
        RecordUnknown(aggregate, CanBeUnknown(aggregate.starting));
        while (true)
        {
            var next = Visit(aggregate.expression, new Scope(scope, aggregate.identifier, accumulator, CanBeUnknown(aggregate)));
            var joined = UncertaintyShape.Join(accumulator, UncertaintyShape.Conform(next, type));
            if (!RecordUnknown(aggregate, CanBeUnknown(aggregate.expression)) && Equals(joined, accumulator))
            {
                Record(aggregate, accumulator);
                return accumulator;
            }

            accumulator = joined;
        }
    }

    #endregion

    private static bool IsList(Expression? expression, UncertaintyShape? shape) =>
        TypeOf(expression) is { } type ? type is ListTypeSpecifier : shape is UncertaintyShape.ListShape;

    private static TypeSpecifier? TypeOf(Expression? expression) =>
        expression?.GetTypeSpecifier()
        ?? (expression as As)?.asTypeSpecifier
        ?? (expression as As)?.asType?.ToNamedType();

    /// <summary>The names a query brings into scope, innermost first.</summary>
    private sealed record Scope(Scope? Outer, string? Name, UncertaintyShape? Shape, bool CanBeUnknown)
    {
        public static Scope? Find(Scope? scope, string? name)
        {
            while (scope is not null && scope.Name != name)
                scope = scope.Outer;
            return scope;
        }
    }
}
