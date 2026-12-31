/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.Compiler.Uncertainty;
using Hl7.Cql.Elm;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using Expression = Hl7.Cql.Elm.Expression;

namespace Hl7.Cql.Compiler;

/// <summary>
/// Values that can be an uncertainty. ELM types such a value as an Integer; its <see cref="UncertaintyShape"/> is what
/// makes it a <see cref="CqlUncertain{T}"/> in the generated code.
/// </summary>
/// <remarks>
/// The translation of an element has the .NET type that follows from its ELM type and its shape
/// (<see cref="ConvertToShape"/>). What its parent then needs from it is planned before the parent is translated
/// (<see cref="PlanOperands"/>) and applied to the translation of the operand (<see cref="AsPlanned"/>), so the
/// translation of an operator sees operands it can work with. None of this runs when no value is an uncertainty to begin with.
/// <para>
/// A value typed as a choice or Any is an object. An uncertainty that is one value is held in it as an Integer, and a
/// list or tuple with uncertainties in it as the type that has one wherever it can (<see cref="LiftedType"/>).
/// </para>
/// </remarks>
partial class CodeBuilderContext
{
    /// <summary>What the parent of an operand needs from it.</summary>
    /// <param name="Use">How it uses an uncertainty in the operand.</param>
    /// <param name="Target">The type it needs, or <see langword="null"/> for the operand's own.</param>
    private readonly record struct OperandPlan(OperandUse Use, Type? Target = null);

    private static readonly Type UncertainType = typeof(CqlUncertain<int>?);

    /// <summary>The shapes in the library, or <see langword="null"/> when no value is an uncertainty to begin with.</summary>
    private readonly LibraryUncertaintyShapes? _shapes =
        codeBuilderSettings.UncertaintySources is UncertaintySources.None ? null : libraryContext.UncertaintyShapes;

    /// <summary>Whether the definition being built is the lifted variant of a function.</summary>
    private readonly bool _lifted = lifted;

    /// <summary>The plan for the operands of the element being translated.</summary>
    private Dictionary<Element, OperandPlan>? _operandPlans;

    /// <summary>The queries that need one value for every element of their source (see <see cref="PlanConvertedSource"/>).</summary>
    private readonly HashSet<Query> _everyValueQueries = new(ReferenceEqualityComparer.Instance);

    private UncertaintyShape? ShapeOf(Element? element) =>
        element is null ? null : _shapes?.ShapeOf(element, _lifted);

    #region Types

    /// <summary>The .NET type of a value with the given ELM type and shape.</summary>
    private Type? TypeFor(TypeSpecifier? typeSpecifier, UncertaintyShape? shape)
    {
        if (shape is null || shape.Equals(UncertaintyShape.Any))
            return TypeFor(typeSpecifier);

        if (shape.Equals(UncertaintyShape.Uncertain))
            return UncertainType;

        switch (shape, UncertaintyShape.Simplified(typeSpecifier))
        {
            case (UncertaintyShape.ListShape list, ListTypeSpecifier type):
                return typeof(IEnumerable<>).MakeGenericType(TypeFor(type.elementType, list.Element)!);

            case (UncertaintyShape.TupleShape tuple, TupleTypeSpecifier { element: { } elements }):
                return _tupleBuilderCache.CreateOrGetTupleTypeFor(
                    elements.SelectToArray(e => (TypeFor(e.elementType ?? e.type, tuple.Elements.GetValueOrDefault(e.name))!, e.name)));

            default:
                throw this.NewExpressionBuildingException($"A value of the type {typeSpecifier} cannot hold an uncertainty as {shape}.");
        }
    }

    /// <summary>
    /// The ELM type of <paramref name="element"/>. The reference translator leaves it out of what it makes up itself, as
    /// the <c>Coalesce</c> in what it writes for <c>Take</c>; it is then that of what the element gives.
    /// </summary>
    private static TypeSpecifier? TypeSpecifierOf(Element? element) =>
        element?.GetTypeSpecifier() ?? element switch
        {
            Elm.As e                                       => e.asTypeSpecifier ?? e.asType?.ToNamedType(),
            Elm.If e                                       => TypeSpecifierOf(e.then) ?? TypeSpecifierOf(e.@else),
            Elm.Case e                                     => e.caseItem?.Select(item => TypeSpecifierOf(item.then)).FirstOrDefault(type => type is not null) ?? TypeSpecifierOf(e.@else),
            Elm.Coalesce { operand: { Length: > 1 } } e    => e.operand.Select(TypeSpecifierOf).FirstOrDefault(type => type is not null),
            _                                              => null,
        };

    /// <summary><paramref name="type"/> with an uncertainty wherever it has an Integer.</summary>
    private Type LiftedType(Type type) => ReplaceInType(type, typeof(int?), UncertainType);

    /// <summary><paramref name="type"/> with an Integer wherever it has an uncertainty.</summary>
    private Type PlainType(Type type) => ReplaceInType(type, UncertainType, typeof(int?));

    private Type ReplaceInType(Type type, Type replaced, Type replacement)
    {
        if (type == replaced)
            return replacement;

        if (type.IsTupleBaseType())
        {
            var elements = type.GetProperties().SelectToArray(
                p => (type: ReplaceInType(p.PropertyType, replaced, replacement), name: p.GetCustomAttribute<CqlDefinitionAttribute>()!.Name));
            return _tupleBuilderCache.CreateOrGetTupleTypeFor(elements);
        }

        return ListElementTypeOf(type) is { } elementType
               && ReplaceInType(elementType, replaced, replacement) is var newElementType
               && newElementType != elementType
            ? typeof(IEnumerable<>).MakeGenericType(newElementType)
            : type;
    }

    private static bool HasUncertainty(Type type) =>
        type == UncertainType
        || (type.IsTupleBaseType() && type.GetProperties().Any(p => HasUncertainty(p.PropertyType)))
        || (ListElementTypeOf(type) is { } elementType && HasUncertainty(elementType));

    private static Type? ListElementTypeOf(Type type) =>
        type.IsArray ? type.GetElementType()
        : type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? type.GetGenericArguments()[0]
        : null;

    #endregion

    #region Operands

    /// <summary>What <paramref name="element"/> needs from each of its operands that is not taken as it is.</summary>
    private Dictionary<Element, OperandPlan>? PlanOperands(Element element)
    {
        if (element is not Expression expression || UncertaintyOperators.RuleFor(expression) is not { } rule)
            return null;

        Dictionary<Element, OperandPlan>? plans = null;
        var hasInterval = new Lazy<bool>(() => rule.Operands.SelectMany(o => o.Read(expression)).Any(IsInterval));

        foreach (var operand in rule.Operands)
        {
            foreach (var value in operand.Read(expression))
            {
                var use = operand.Use is OperandUse.KeepsInList
                    ? hasInterval.Value ? OperandUse.OneValue : OperandUse.Keeps
                    : operand.Use;

                if (value is null || use is OperandUse.Keeps)
                    continue;

                if (use is OperandUse.EveryValue)
                    PlanConvertedSource(value);
                if (ShapeOf(value) is not null)
                    plan(value, new(use));
            }
        }

        // An operator that gives one of its operands needs them all as the type of its result.
        var resultType = ShapeOf(expression) is { } shape && TypeSpecifierOf(expression) is { } typeSpecifier
            ? TypeFor(typeSpecifier, shape)
            : null;

        switch (expression)
        {
            case If @if:
                target(resultType, @if.then, @if.@else);
                break;

            case Case @case:
                target(resultType, [.. @case.caseItem?.Select(item => item.then) ?? [], @case.@else]);
                if (@case.comparand is not null)
                    alignStructures([@case.comparand, .. @case.caseItem?.Select(item => item.when) ?? []]);
                break;

            case Coalesce { operand: { Length: > 1 } operands }:
                target(resultType, operands);
                break;

            case List list when resultType is not null:
                target(ListElementTypeOf(resultType), list.element);
                break;

            case Elm.As { operand: { } operand } when ShapeOf(expression) is null && ShapeOf(operand) is { } operandShape && operandShape != UncertaintyShape.Any:
                plan(operand, new(OperandUse.OneValue));
                break;

            case Query { aggregate: { } aggregate } when ShapeOf(aggregate) is { } accumulator:
                target(TypeFor(aggregate.GetTypeSpecifier() ?? TypeSpecifierOf(aggregate.expression), accumulator), aggregate.expression, aggregate.starting);
                break;

            case Query query when _everyValueQueries.Contains(query):
                plan(query.source[0].expression, new(OperandUse.EveryValue));
                break;

            case FunctionRef { operand: { } arguments } call:
                planArguments(call, arguments);
                break;

            case Equal or NotEqual or Elm.Equivalent:
                alignStructures(((Elm.BinaryExpression)expression).operand);
                break;

            case Union or Intersect or Except:
                align(((Elm.NaryExpression)expression).operand);
                break;

            case IndexOf e:
                alignElement(e.source, e.element);
                break;

            case Contains or Elm.ProperContains or In or Elm.ProperIn or Elm.Includes or Elm.ProperIncludes or Elm.IncludedIn or Elm.ProperIncludedIn when !hasInterval.Value:
                if (((Elm.BinaryExpression)expression).operand is not [{ } left, { } right])
                    break;
                if (expression is In or Elm.ProperIn or Elm.IncludedIn or Elm.ProperIncludedIn)
                    (left, right) = (right, left);
                if (expression is Elm.Includes or Elm.ProperIncludes or Elm.IncludedIn or Elm.ProperIncludedIn && IsList(right))
                    align(left, right);
                else
                    alignElement(left, right);
                break;
        }

        return plans;

        void plan(Element operand, OperandPlan operandPlan) => (plans ??= new(ReferenceEqualityComparer.Instance))[operand] = operandPlan;

        void target(Type? type, params Expression?[]? operands)
        {
            if (type is null)
                return;
            foreach (var operand in operands ?? [])
            {
                if (operand is not null)
                    plan(operand, new(OperandUse.Keeps, type));
            }
        }

        // The operands as one type, so that a list or tuple with an uncertainty and one without it can be compared.
        void align(params Expression?[]? operands)
        {
            var joined = (operands ?? []).Aggregate((UncertaintyShape?)null, (s, operand) => UncertaintyShape.Join(s, ShapeOf(operand)));
            foreach (var operand in operands ?? [])
                alignTo(joined, operand);
        }

        // The comparison of two single values takes an Integer and an uncertainty as they are.
        void alignStructures(params Expression?[]? operands)
        {
            if ((operands ?? []).Any(operand => ShapeOf(operand) is UncertaintyShape.ListShape or UncertaintyShape.TupleShape))
                align(operands);
        }

        void alignElement(Expression? list, Expression? item)
        {
            var joined = UncertaintyShape.Join(UncertaintyShape.ElementOf(ShapeOf(list)), ShapeOf(item));
            alignTo(UncertaintyShape.ListOf(joined), list);
            alignTo(joined, item);
        }

        void alignTo(UncertaintyShape? joined, Expression? operand)
        {
            if (TypeSpecifierOf(operand) is { } type && UncertaintyShape.Conform(joined, type) is { } aligned && !aligned.Equals(ShapeOf(operand)))
                target(TypeFor(type, aligned), operand);
        }

        void planArguments(FunctionRef call, Expression[] arguments)
        {
            var callee = CalleeOf(call);
            var operands = callee?.Function.Operands.ToArray();
            for (var i = 0; i < arguments.Length; i++)
            {
                if (callee is { Lifted: true } && UncertaintyShape.Lift(operands![i].GetTypeSpecifier()) is { } lifted)
                    target(TypeFor(operands[i].GetTypeSpecifier(), lifted), arguments[i]);
                else if (ShapeOf(arguments[i]) is not null)
                    plan(arguments[i], new(OperandUse.OneValue));
            }
        }
    }

    /// <summary>
    /// An aggregate over a list of Integers has the elements converted by a query when it takes another type
    /// (<c>Avg</c> takes Decimals). The conversion of a wider uncertainty is null, which the aggregate would leave out,
    /// so the query has to find it.
    /// </summary>
    private void PlanConvertedSource(Expression source)
    {
        if (source is Query
            {
                source: [{ expression: { } list, alias: var alias }],
                let: null or [],
                relationship: null or [],
                where: null,
                aggregate: null,
                @return.expression: { } returned,
            } query
            && Unconverted(returned) is AliasRef { name: var name }
            && name == alias
            && Equals(ShapeOf(list), UncertaintyShape.ListOf(UncertaintyShape.Uncertain)))
            _everyValueQueries.Add(query);
    }

    /// <summary>What <paramref name="expression"/> converts to another type, or the expression itself when it is no conversion.</summary>
    private static Expression Unconverted(Expression expression)
    {
        while (expression is ToDecimal or ToLong or ToQuantity or Elm.Convert && ((Elm.UnaryExpression)expression).operand is { } operand)
            expression = operand;
        return expression;
    }

    /// <summary><paramref name="expression"/>, the translation of <paramref name="element"/>, as what its parent needs.</summary>
    private CodeExpression AsPlanned(Element element, CodeExpression expression)
    {
        if (_operandPlans?.TryGetValue(element, out var plan) is not true)
            return expression;

        if (plan.Target is { } target)
            return ChangeType(expression, target, throwOnError: true);

        if (plan.Use is OperandUse.Keeps)
            return expression;

        if (ShapeOf(element) is null || expression.Type == UncertainType)
            return ChangeType(expression, PlainType(expression.Type), throwOnError: true);

        return plan.Use is OperandUse.EveryValue && ListElementTypeOf(expression.Type) == UncertainType
            ? BindCqlOperator(nameof(ICqlOperators.CertainValues), expression)
            : ChangeType(CertainValueOf(expression), PlainType(expression.Type), throwOnError: true);
    }

    /// <summary>
    /// <paramref name="value"/>, or null when it is, or holds, an uncertainty of more than one value. An uncertainty
    /// itself becomes an Integer; the type of any other value stays as it is.
    /// </summary>
    private CodeExpression CertainValueOf(CodeExpression value) =>
        value.Type == UncertainType
            ? BindCqlOperator(nameof(ICqlOperators.CertainValue), value)
            : _cqlOperatorsBinder.BindToMethod(nameof(ICqlOperators.CertainOrNull), [value], [value.Type]);


    /// <summary>Whether <paramref name="value"/>, an uncertainty or an object, is an uncertainty of more than one value.</summary>
    private CodeExpression IsWide(CodeExpression value) =>
        value.Type == typeof(object)
            ? value.NewTypeIsExpression(typeof(CqlUncertain<int>))
            : new CodeBinary(
                CodeBinaryOp.AndAlso,
                new CodeBinary(CodeBinaryOp.NotEqual, value, new CodeConstant(null, value.Type)),
                new CodeBinary(CodeBinaryOp.Equal, CertainValueOf(value), new CodeConstant(null, value.Type == UncertainType ? typeof(int?) : value.Type)));

    #endregion

    #region Results

    /// <summary>
    /// <paramref name="expression"/>, the translation of <paramref name="element"/>, as the type that the element's ELM
    /// type and shape give it, or <see langword="null"/> when the shape has no say in it.
    /// </summary>
    private CodeExpression? ConvertToShape(Element element, CodeExpression expression)
    {
        if (ShapeOf(element) is not { } shape)
        {
            return HasUncertainty(expression.Type)
                ? throw this.NewExpressionBuildingException(
                    $"The value is an uncertainty ({expression.Type.ToCSharpString(MessageTypeFormat)}), but {element.GetType().Name} is not known to give one here. This is an error in the compiler.")
                : null;
        }

        if (expression is CodeLocal { IsNotNull: true } narrowed && UnnarrowedOf(narrowed) is not null)
            return expression;

        return TypeSpecifierOf(element) is { } typeSpecifier
            ? ChangeType(expression, TypeFor(typeSpecifier, shape)!, throwOnError: true)
            : expression;
    }

    /// <summary>
    /// <paramref name="expression"/>, or null when an operand for which null has a meaning of its own is an uncertainty
    /// of more than one value.
    /// </summary>
    private CodeExpression NullWhenWide(Element element, CodeExpression expression)
    {
        if (element is not Expression parent || UncertaintyOperators.RuleFor(parent) is not { } rule)
            return expression;

        CodeExpression? anyIsWide = null;
        foreach (var operand in rule.Operands.Where(o => o.Use is OperandUse.NullResult).SelectMany(o => o.Read(parent)))
        {
            if (operand is null || ShapeOf(Unconverted(operand)) is null)
                continue;

            // An Integer that stands for an uncertainty is one value.
            var value = TranslateUnplanned(Unconverted(operand));
            if (value is CodeCast { Operand.Type: var from } && from != typeof(object))
                continue;

            var isWide = IsWide(value);
            anyIsWide = anyIsWide is null ? isWide : new CodeBinary(CodeBinaryOp.OrElse, anyIsWide, isWide);
        }

        if (ListWithSkippedNulls(parent) is { } list)
            anyIsWide = HasUnknownElement(list, parent is Mode);

        if (anyIsWide is null)
            return expression;

        var type = expression.Type.MakeNullable();
        return new CodeConditional(anyIsWide, new CodeConstant(null, type), expression, type);
    }

    private CodeExpression TranslateUnplanned(Expression expression)
    {
        var plans = _operandPlans;
        _operandPlans = null;
        var translated = TranslateArg(expression);
        _operandPlans = plans;
        return translated;
    }

    #endregion

    #region Unknown values

    // A value calculated from an uncertainty of more than one value can be null, as ToDecimal of one is, and an operator
    // that skips the nulls in a list would then give the result of the other elements, which is not the result. So it is
    // tested first whether an element is unknown. The test looks at what the element was calculated from, because an
    // element can also be null for a reason of its own, and is then skipped. Where only the value can be seen, as through
    // a reference to a definition, a null counts as unknown.

    /// <summary>The expression <see cref="Operand"/> with the test whether it is unknown as its value.</summary>
    private sealed class UnknownTest(Expression operand) : Expression
    {
        public Expression Operand { get; } = operand;
    }

    /// <summary>The list that <paramref name="expression"/> skips the nulls of, when one of them can be unknown.</summary>
    private Expression? ListWithSkippedNulls(Expression expression)
    {
        var list = expression switch
        {
            AggregateExpression e => e.source,
            Exists e              => e.operand,
            Elm.Combine e         => e.source,
            _                     => null,
        };

        // The elements that this query converts are looked at as they are before the conversion.
        return CanBeUnknown(list) && !(list is Query query && _everyValueQueries.Contains(query) && !CanBeUnknown(query.source[0].expression))
            ? list
            : null;
    }

    private bool CanBeUnknown(Element? element) => element is not null && _shapes?.CanBeUnknown(element, _lifted) is true;

    /// <summary>
    /// The test whether an element of <paramref name="list"/> is unknown, or <see langword="null"/> when none can be.
    /// </summary>
    private CodeExpression? HasUnknownElement(Expression list, bool inTuples)
    {
        if (!CanBeUnknown(list))
            return null;

        // A tuple is not null when an element of it is.
        if (!inTuples && TypeSpecifierOf(list) is ListTypeSpecifier { elementType: TupleTypeSpecifier })
            return null;

        switch (list)
        {
            case List { element: { } elements }:
                return AnyOf(elements.Select(IsUnknown));

            case Query { aggregate: null, @return.expression: { } returned } query when IsList(query):
                var tests = new Query
                {
                    source = query.source,
                    let = query.let,
                    relationship = query.relationship,
                    where = query.where,
                    @return = new ReturnClause
                    {
                        distinct = false,
                        expression = new UnknownTest(returned) { resultTypeName = SystemTypes.BooleanType.name },
                    },
                    resultTypeSpecifier = SystemTypes.BooleanType.ToListType(),
                };
                return IsTrue(BindCqlOperator(nameof(ICqlOperators.AnyTrue), TranslateUnplanned(tests)));

            default:
                return IsNullOrHasNull(TranslateUnplanned(list));
        }
    }

    /// <summary>
    /// The test whether the value of <paramref name="expression"/> is unknown, or <see langword="null"/> when it cannot be.
    /// </summary>
    private CodeExpression? IsUnknown(Expression? expression)
    {
        if (expression is null || !CanBeUnknown(expression))
            return null;

        switch (expression)
        {
            case If @if:
                return new CodeConditional(
                    TranslateUnplanned(@if.condition).Coalesce(),
                    IsUnknown(@if.then) ?? new CodeConstant(false, typeof(bool)),
                    IsUnknown(@if.@else) ?? new CodeConstant(false, typeof(bool)),
                    typeof(bool));

            case Elm.Tuple tuple:
                return AnyOf(tuple.element.Select(element => IsUnknown(element.value)));

            case First { source: { } list }:
                return HasUnknownElement(list, inTuples: false);

            case Last { source: { } list }:
                return HasUnknownElement(list, inTuples: false);

            case SingletonFrom { operand: { } list }:
                return HasUnknownElement(list, inTuples: false);

            // Whether these have a value depends on more than whether an operand is an uncertainty.
            case TruncatedDivide or Min or Max when ShapeOf(expression) is not null:
            case Elm.Case or Elm.Coalesce or Indexer or Elm.Property or Elm.Query or Elm.List or Elm.FunctionRef or Elm.ExpressionRef or Elm.AliasRef or Elm.QueryLetRef or Elm.IdentifierRef:
                return IsNullOrHasNull(TranslateUnplanned(expression));
        }

        if (ListWithSkippedNulls(expression) is { } skipping)
            return HasUnknownElement(skipping, expression is Mode);

        return AnyOf(UncertaintyOperators.RuleFor(expression)!.Operands.SelectMany(rule => rule.Read(expression).Select(operand =>
            operand is not null && ShapeOf(operand) is not null && (rule.Use is not OperandUse.Keeps || expression is Modulo)
                ? AnyOf([IsWide(TranslateUnplanned(operand)), IsUnknown(operand)])
                : IsUnknown(operand))));
    }

    /// <summary>Whether <paramref name="value"/> is null or, when it is a list, an element of it is.</summary>
    private CodeExpression? IsNullOrHasNull(CodeExpression value)
    {
        if (ListElementTypeOf(value.Type) is { } elementType)
        {
            return !elementType.IsValueType || elementType.IsNullableValueType(out _)
                ? IsTrue(_cqlOperatorsBinder.BindToMethod(nameof(ICqlOperators.ContainsNull), [value], [elementType]))
                : null;
        }

        return !value.Type.IsValueType || value.Type.IsNullableValueType(out _)
            ? new CodeBinary(CodeBinaryOp.Equal, value, new CodeConstant(null, value.Type))
            : null;
    }

    private static CodeExpression? AnyOf(IEnumerable<CodeExpression?> tests) =>
        tests.OfType<CodeExpression>().Aggregate((CodeExpression?)null, (any, test) => any is null ? test : new CodeBinary(CodeBinaryOp.OrElse, any, test));

    private static CodeExpression IsTrue(CodeExpression test) =>
        new CodeBinary(CodeBinaryOp.Equal, test, new CodeConstant(true, typeof(bool?)));

    #endregion

    #region Operators

    /// <summary>
    /// The membership of an uncertain point in an interval, or <see langword="null"/> when <paramref name="element"/>
    /// is anything else. <c>In</c> is the only operator for it.
    /// </summary>
    private CodeExpression? UncertainPointInInterval(Element element)
    {
        if (_shapes is null || element is not (Contains or Elm.Includes or Elm.IncludedIn) || ((Elm.BinaryExpression)element).operand is not [{ } interval, { } point])
            return null;

        if (element is Elm.IncludedIn)
            (interval, point) = (point, interval);

        return IsInterval(interval) && Equals(ShapeOf(point), UncertaintyShape.Uncertain)
            ? BindCqlOperator<object>(nameof(ICqlOperators.In), point, interval, ((IGetPrecision)element).GetPrecision())
            : null;
    }

    private static bool IsInterval(Expression? expression) => expression?.GetTypeSpecifier() is IntervalTypeSpecifier;

    private static bool IsList(Expression? expression) => expression?.GetTypeSpecifier() is ListTypeSpecifier;

    /// <summary><c>x as T</c> where the result can hold an uncertainty.</summary>
    private CodeExpression AsUncertain(Elm.As @as, UncertaintyShape shape)
    {
        var type = TypeFor(TypeSpecifierOf(@as), shape)!;
        var operand = TranslateArg(@as.operand!);
        if (operand.Type == type)
            return operand;

        // Within a branch for another type the value is not a T, but the cast is still that of the reference.
        if (operand is CodeLocal { IsNotNull: true } narrowed && UnnarrowedOf(narrowed) is { } unnarrowed)
            operand = unnarrowed;

        return operand.Type == typeof(object)
            ? FromObject(operand, type, @as.strict ? CodeCastKind.Cast : CodeCastKind.As)
            : ChangeType(operand, type, throwOnError: true);
    }

    /// <summary>
    /// The test whether <paramref name="operand"/>, which can hold an uncertainty, is a <paramref name="type"/>, or
    /// <see langword="null"/> when that is the same test as for any other value.
    /// </summary>
    private CodeExpression? UncertainTypeTest(CodeExpression operand, Type type)
    {
        if (HasUncertainty(operand.Type))
        {
            return type == PlainType(operand.Type) ? new CodeBinary(CodeBinaryOp.NotEqual, operand, new CodeConstant(null, operand.Type))
                : operand.Type == UncertainType && type != typeof(object) ? new CodeConstant(false, typeof(bool))
                : null;
        }

        return operand.Type == typeof(object) && LiftedType(type) is var lifted && lifted != type
            ? new CodeBinary(CodeBinaryOp.OrElse, operand.NewTypeIsExpression(type), operand.NewTypeIsExpression(lifted))
            : null;
    }

    /// <summary>
    /// An object as <paramref name="type"/>, which has an uncertainty in it. The object can also hold the value with
    /// Integers in their place.
    /// </summary>
    private CodeExpression FromObject(CodeExpression value, Type type, CodeCastKind castKind)
    {
        if (type == UncertainType)
        {
            var uncertain = BindCqlOperator(nameof(ICqlOperators.AnyToUncertain), value);
            return castKind is CodeCastKind.As
                ? uncertain
                : new CodeBinary(CodeBinaryOp.Coalesce, uncertain, new CodeCast(new CodeCast(value, typeof(int?), CodeCastKind.Cast), UncertainType, CodeCastKind.Cast));
        }

        var liftedType = LiftedType(type);
        var fromLifted = ChangeType(new CodeCast(value, liftedType, CodeCastKind.As), type, throwOnError: true);
        var fromPlain = ChangeType(new CodeCast(value, PlainType(type), castKind), type, throwOnError: true);

        // Both operands of ?? can be evaluated first, so a cast that can fail is not one of them.
        return castKind is CodeCastKind.As
            ? new CodeBinary(CodeBinaryOp.Coalesce, fromLifted, fromPlain)
            : new CodeConditional(value.NewTypeIsExpression(liftedType), fromLifted, fromPlain, type);
    }

    /// <summary>
    /// The conversion of <paramref name="input"/> to <paramref name="outputType"/> when one of them is or holds an
    /// uncertainty; <see langword="null"/> when there is none, or when it is one of element to element.
    /// </summary>
    private CodeExpression? ChangeUncertainty(CodeExpression input, Type outputType)
    {
        if (_shapes is null || input.Type == outputType || input.IsNullConstant())
            return null;

        if (input.Type == UncertainType)
        {
            if (outputType == typeof(object))
                return BindCqlOperator(nameof(ICqlOperators.UncertainToAny), input);

            var value = input is CodeCast { Operand: { } integer } && integer.Type == typeof(int?)
                ? integer
                : BindCqlOperator(nameof(ICqlOperators.CertainValue), input);
            return outputType == typeof(int?) ? value : ChangeType(value, outputType, throwOnError: true);
        }

        if (outputType == UncertainType)
        {
            return input.Type == typeof(object)
                ? FromObject(input, outputType, CodeCastKind.As)
                : new CodeCast(input.Type == typeof(int) ? input : ChangeType(input, typeof(int?), throwOnError: true), outputType, CodeCastKind.Cast);
        }

        if (outputType == typeof(object) && HasUncertainty(input.Type))
            return new CodeCast(ChangeType(input, LiftedType(input.Type), throwOnError: true), outputType, CodeCastKind.Cast);

        return input.Type == typeof(object) && HasUncertainty(outputType)
            ? FromObject(input, outputType, CodeCastKind.As)
            : null;
    }

    #endregion

    #region Functions

    /// <summary>The function <paramref name="call"/> is to, when that is known.</summary>
    private UncertaintyCall? CalleeOf(FunctionRef call)
    {
        var callee = _shapes?.CallOf(call, _lifted);
        return callee is { IsAmbiguous: true }
            ? throw this.NewExpressionBuildingException(
                $"The call of {call.name} can be to more than one function, and an uncertainty is passed to or returned by one of them. Give the call a signature.")
            : callee;
    }

    /// <summary>
    /// A call to the lifted variant of a function. It is a method of its own, by a name of its own, because a null
    /// argument fits the parameter types of both.
    /// </summary>
    private CodeExpression LiftedFunctionRef(FunctionRef call, UncertaintyCall callee)
    {
        var libraryName = _libraryContext.GetLibraryVersionedIdentifierFromAlias(call.libraryName, throwError: false)
                          ?? throw this.NewExpressionBuildingException($"Local library {call.libraryName} is not defined; are you missing a using statement?");
        var (name, version) = SplitLibraryVersionedIdentifier(libraryName);
        return new CodeDefinitionCall(
            name,
            version,
            callee.Library.LiftedName(call.name),
            libraryName == _libraryContext.LibraryVersionedIdentifier,
            [CodeContextParameter.Instance, .. TranslateArgs(call.operand)],
            TypeFor(call.GetTypeSpecifier(), callee.Result)!);
    }

    #endregion
}
