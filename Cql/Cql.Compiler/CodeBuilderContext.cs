/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions;
using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.Compiler.Infrastructure;
using Hl7.Cql.Elm;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;
using TypeConverter = Hl7.Cql.Conversion.TypeConverter;

namespace Hl7.Cql.Compiler;

using DateTime = Hl7.Cql.Elm.DateTime;
using ListTypeSpecifier = Hl7.Cql.Elm.ListTypeSpecifier;
using NamedTypeSpecifier = Hl7.Cql.Elm.NamedTypeSpecifier;
using Tuple = Hl7.Cql.Elm.Tuple;

#region Context

/// <summary>
/// The CodeBuilderContext class maintains scope information for the traversal of ElmPackage statements.
/// </summary>
/// <remarks>
/// Translates ELM nodes into <see cref="CodeExpression"/> trees.
/// </remarks>
internal partial class CodeBuilderContext
(
    ILogger<CodeBuilder> logger,
    CodeBuilderSettings codeBuilderSettings,
    CqlOperatorsBinder cqlOperatorsBinder,
    TupleBuilderCache tupleBuilderCache,
    TypeResolver typeResolver,
    TypeConverter typeConverter,
    CqlContextBinder cqlContextBinder,
    LibraryCodeBuilderContext libraryContext,
    Dictionary<string, CodeLocal>? operands = null, // Parameters for function definitions. Used during ProcessExpressionDef.
    bool lifted = false // Whether to build the lifted variant of a function. Used during ProcessExpressionDef.
)
{
    private readonly ILogger<CodeBuilder> _logger = logger;
    private readonly CodeBuilderSettings _codeBuilderSettings = codeBuilderSettings;
    private readonly CqlOperatorsBinder _cqlOperatorsBinder = cqlOperatorsBinder;
    private readonly TupleBuilderCache _tupleBuilderCache = tupleBuilderCache;
    private readonly TypeResolver _typeResolver = typeResolver;
    private readonly TypeConverter _typeConverter = typeConverter;
    private readonly CqlContextBinder _cqlContextBinder = cqlContextBinder;
    private readonly LibraryCodeBuilderContext _libraryContext = libraryContext;
    private readonly Dictionary<string, CodeLocal>? _operands = operands;

    /// <summary>
    /// The declared ELM type of each function operand in <see cref="_operands"/>, keyed by operand
    /// name. An <see cref="OperandRef"/> may carry no result type of its own, so this is where the
    /// alternatives of a choice-typed operand come from.
    /// </summary>
    private readonly Dictionary<string, TypeSpecifier> _operandTypeSpecifiers = new();

    // NOTE(phase4): the old builder carried an IExpressionMutator list here, documented as
    // "Not used yet, since it's always empty". That (Expression-based) hook was dropped in the
    // IR port; see Mutate below.

    private ImmutableStack<Element> _elementStack = ImmutableStack<Element>.Empty;

    /// <summary>
    /// Contains query aliases and let declarations, and any other symbol that is now "in scope"
    /// </summary>
    private ImmutableStack<(object? id, string? impliedAlias, IReadOnlyDictionary<string, (CodeExpression expr, Element element)>? scopes)>
        _impliedAliasAndScopesStack =
            ImmutableStack<(object? id, string? impliedAlias, IReadOnlyDictionary<string, (CodeExpression expr, Element element)>? scopes)>.Empty;

    private static Type[] NoTypes { get; } = [];

    private CodeExpression BindCqlOperator<TArg>(
        string methodName,
        params TArg?[] args) =>
        _cqlOperatorsBinder.BindToMethod(methodName, TranslateArgs(args), NoTypes);

    private CodeExpression BindCqlOperator<TArg>(
        string methodName,
        TArg?[] args,
        Type[] typeArgs) =>
        _cqlOperatorsBinder.BindToMethod(methodName, TranslateArgs(args), typeArgs);

    [DebuggerStepThrough]
    private Type[] TranslateTypes<TType>(params TType?[] args) =>
        args switch
        {
            Type[] types => types,
            { } objects  => objects.SelectToArray(obj => TranslateType(obj!)),
            _            => [],
        };

    [DebuggerStepThrough]
    private Type TranslateType<TType>(TType? arg) =>
        arg switch
        {
            Type type                             => type,
            XmlQualifiedName xmlQualifiedName     => ResolveElmType(xmlQualifiedName.Name)!,
            NamedTypeSpecifier namedTypeSpecifier => TranslateType(namedTypeSpecifier.name)!,
            null                                  => throw this.NewExpressionBuildingException("Cannot translate null to a type"),
            _                                     => throw this.NewExpressionBuildingException($"Cannot translate '{arg}' to a type"),
        };

    [DebuggerStepThrough]
    private CodeExpression[] TranslateArgs<TArg>(params TArg?[] args) =>
        args switch
        {
            CodeExpression[] expressions => expressions,
            { } objects                => objects.SelectToArray(obj => TranslateArg(obj!)),
            _                          => [],
        };

    [DebuggerStepThrough]
    internal CodeExpression TranslateArg<TArg>(TArg? arg) =>
        arg switch
        {
            CodeExpression expression => expression,
            Element element         => TranslateElement(element),
            null                    => new CodeConstant(null, typeof(TArg)),
            _                       => new CodeConstant(arg, arg.GetType()),
        };

    private CodeExpression TranslateElement(Element element) =>
        this.CatchRethrowExpressionBuildingException(_ =>
        {
            using (PushElement(element))
            {
                /*
                This code is useful for setting breakpoints to inspect the expression tree at a specific element.
                The ELM json must be modified to add an annotation tags with a debug counter first.

                var debugCounter = element.annotation
                                          ?.OfType<Annotation>()
                                          .FirstOrDefault()?.t.FirstOrDefault(t => t.name == "debug")
                                          ?.value;
                if (debugCounter == "42") // Identify the correct debug counter from the ELM file
                {
                    ; // Set a breakpoint here
                }
                */

                var plans = _operandPlans;
                _operandPlans = _shapes is null ? null : PlanOperands(element);

                CodeExpression? expression = element switch
                {
                    //@formatter:off
                    // An operand that can be an uncertainty (see CodeBuilderContext.Uncertainty.cs)
                    As e when ShapeOf(e) is { } shape                          => AsUncertain(e, shape),
                    _ when UncertainPointInInterval(element) is { } membership => membership,
                    UnknownTest e                                              => IsUnknown(e.Operand) ?? new CodeConstant(false, typeof(bool)),

                    Ratio e            => Ratio(e),
                    Flatten e          => BindCqlOperator(nameof(ICqlOperators.Flatten), e.operand),
                    Negate e           => Negate(e),
                    As e               => As(e),
                    Case e             => Case(e),
                    Interval { low: Null, high: Null } e when TypeFor(e, throwIfNotFound: false) == typeof(CqlInterval<object>) => AnyPointInterval(e),
                    ToTime e           => ChangeType(e.operand!, _typeResolver.TimeType),
                    ToBoolean e        => ChangeType(e.operand!, typeof(bool?)),
                    ToString e         => ChangeType(e.operand!, typeof(string)),
                    ToConcept e        => ChangeType(e.operand!, _typeResolver.ConceptType),
                    ToDate e           => ChangeType(e.operand!, _typeResolver.DateType),
                    ToDecimal e        => ChangeType(e.operand!, typeof(decimal?)),
                    ToInteger e        => ChangeType(e.operand!, typeof(int?)),
                    ToDateTime e       => ChangeType(e.operand!, _typeResolver.DateTimeType),
                    ToLong e           => ChangeType(e.operand!, typeof(long?)),
                    ToQuantity e       => ChangeType(e.operand!, _typeResolver.QuantityType),
                    ToRatio e          => ChangeType(e.operand!, _typeResolver.RatioType),
                    Coalesce e         => Coalesce(e),
                    Equivalent e       => Equivalent(e),
                    AliasRef e         => ResolveScope(e.name!).Value,
                    QueryLetRef e      => ResolveScope(e.name!).Value,
                    IdentifierRef e    => IdentifierRef(e),
                    If e               => If(e),
                    IncludedIn e       => IncludedIn(e),
                    Includes e         => Includes(e),
                    Instance e         => Instance(e),
                    Is e               => Is(e),
                    IsNull e           => IsNull(e),
                    List e             => List(e),
                    Literal e          => Literal(e),
                    Message e          => Message(e),
                    Null e             => new CodeConstant(null, TypeFor(e)!),
                    OperandRef e       => OperandRef(e),
                    ProperContains e   => ProperContains(e),
                    ProperIn e         => ProperIn(e),
                    ProperIncludedIn e => ProperIncludedIn(e),
                    ProperIncludes e   => ProperIncludes(e),
                    Property e         => Property(e),
                    Query e            => Query(e),
                    Tuple e            => Tuple(e),

                    // InvokeDefinedFunctionThroughRuntimeContext
                    FunctionRef e => FunctionRef(e),

                    // InvokeDefinitionThroughRuntimeContext
                    CodeRef e       => CodeRef(e),
                    CodeSystemRef e => CodeSystemRef(e),
                    ConceptRef e    => ConceptRef(e),
                    ExpressionRef e => ExpressionRef(e),
                    AnyInValueSet e => BindValueInValueSet(valueExpr: TranslateArg(e.codes), valueSetExpr: TranslateValueSet(e.valueset, e.valuesetExpression),
                                                           isList: true),
                    InValueSet e => BindValueInValueSet(valueExpr: TranslateArg(e.code), valueSetExpr: TranslateValueSet(e.valueset, e.valuesetExpression),
                                                        isList: false),
                    Retrieve e     => Retrieve(e),
                    ValueSetRef e  => ValueSetRef(e),
                    ParameterRef e => ParameterRef(e),

                    // NOTE: Do not rename ICqlOperators.CreateValueSetFacade to ExpandValueSet
                    ExpandValueSet e => _cqlOperatorsBinder.BindToMethod(nameof(ICqlOperators.CreateValueSetFacade), TranslateArgs(GetBindArgs(element)),
                                                                         TranslateTypes(GetTypeArgs(element))),

                    // All other Elm types matches on type name to the ICqlOperators method name
                    _ => _cqlOperatorsBinder.BindToMethod(element.GetType().Name, TranslateArgs(GetBindArgs(element)), TranslateTypes(GetTypeArgs(element))),
                    //@formatter:on
                };

                if (expression is not null)
                {
                    if (_shapes is not null)
                        expression = NullWhenWide(element, expression);

                    expression = ConvertToShape(element, expression) ?? ConvertToResultType();
                }

                _operandPlans = plans;
                if (expression is not null)
                    expression = AsPlanned(element, expression);

                expression = Mutate(element, expression);
                return expression!;

                CodeExpression ConvertToResultType()
                {
                    var tsType = TypeFor(element.resultTypeSpecifier, false);

                    // A narrowed reference keeps its type: the ELM types the reference as what it
                    // is outside the branch that narrows it (see CodeBuilderContext.Narrowing.cs).
                    if (expression is CodeLocal { IsNotNull: true } narrowed
                        && UnnarrowedOf(narrowed) is not null
                        && tsType?.IsAssignableFrom(narrowed.Type) == true)
                        return expression;

                    if (tsType is not null)
                    {
                        return ChangeType(expression!, element.resultTypeSpecifier, throwOnError: true);
                    }

                    return expression!;
                }
            }
        });

    private object?[] GetTypeArgs(Element element)
    {
        // ReSharper disable CoVariantArrayConversion
        object[] types = element switch
        {
            MinValue e => [e.valueType],
            MaxValue e => [e.valueType],
            Elm.Convert e => [e.resultTypeSpecifier],
            _          => NoTypes,
        };
        // ReSharper restore CoVariantArrayConversion
        return types;
    }

    private object?[] GetBindArgs(Element element)
    {
        // ReSharper disable CoVariantArrayConversion
        object?[] args = element switch
        {
            //@formatter:off

            // ORDER MATTERS.

            // special cases
            Collapse e           => Collapse(e),
            Contains e           => Contains(e),
            Union e              => Union(e),
            Combine e            => [e.source, e.separator],
            IndexOf e            => [e.source, e.element],
            Slice e              => [e.source, e.startIndex, e.endIndex],
            Date e               => [e.year, e.month, e.day],
            DateTime e           => [e.year, e.month, e.day, e.hour, e.minute, e.second, e.millisecond, e.timezoneOffset],
            Interval e           => IntervalArgs(e),
            LastPositionOf e     => [e.@string, e.pattern],
            PositionOf e         => [e.pattern, e.@string],
            Quantity e           => [e.value, e.unit], // http://unitsofmeasure.org
            Ratio e              => [e.numerator, e.denominator],
            Round r              => [r.operand, r.precision],
            Split e              => [e.stringToSplit, e.separator],
            SplitOnMatches e     => [e.stringToSplit, e.separatorPattern],
            Substring e          => [e.stringToSub, e.startIndex, e.length],
            Time e               => [e.hour, e.minute, e.second, e.millisecond],
            MinValue or MaxValue => [], // type is a generic type arg

            // special expression types
            UnaryWithPrecision uwp => [uwp.operand, uwp.GetPrecision()],
            NaryWithPrecision nwp  => [.. nwp.operand, nwp.GetPrecision()],
            IHasSource hs          => [hs.source],

            // common expression types
            Elm.UnaryExpression unary   => [unary.operand],
            Elm.BinaryExpression binary => binary.operand,
            TernaryExpression ternary   => ternary.operand,
            NaryExpression nary         => nary.operand,
            OperatorExpression          => [], // nullaries, but all others too.  handle last.

            _ => throw this.NewExpressionBuildingException($"Cannot get arguments for element {element.GetType().FullName}.")
            //@formatter:on
        };
        return args;
        // ReSharper restore CoVariantArrayConversion

        object?[] Collapse(Collapse e)
        {
            var operand = TranslateArg(e.operand![0]!);
            if (_typeResolver.GetListElementCqlIntervalPointType(operand.Type) is { })
            {
                object precision = e.operand switch
                {
                    [_, Quantity quantity, ..] => quantity.unit,
                    _                          => new CodeConstant(null, typeof(string))
                };

                return [operand, precision];
            }

            throw this.NewExpressionBuildingException(
                $"Collapse expects a list of intervals, but got {operand.Type.ToCSharpString(Defaults.TypeCSharpFormat)}");
        }

        object?[] IntervalArgs(Interval e)
        {
            // Translate through object so absent endpoints become object-typed nulls,
            // as they did before this method existed.
            var low = TranslateArg((object?)e.low);
            var high = TranslateArg((object?)e.high);

            // ELM may type an interval's points as a choice (e.g. the
            // Choice<DateTime, Interval<DateTime>> resulting from FHIRHelpers.ToValue), which
            // surfaces here as operands of type object. Without a type to anchor overload
            // resolution on, the binder would arbitrarily pick an element type and emit casts
            // that fail at runtime (see #1350). Anchor the point type on the other operand's
            // static type, or on the single choice alternative that is a valid interval point
            // type, and convert the choice-typed operands with 'as' semantics.
            if (low.Type == typeof(object) || high.Type == typeof(object))
            {
                // The anchored type is lifted to its nullable form: 'as' requires a
                // null-assignable target, and an operand's static type can be a non-nullable
                // value type (e.g. the int from NegateLiteral's -2147483648 special case).
                // The Interval factory overloads take nullable points anyway.
                var pointType =
                    (IsIntervalPointType(low.Type) ? low.Type
                        : IsIntervalPointType(high.Type) ? high.Type
                        : SingleIntervalPointTypeFromChoice(e))?.MakeNullable();

                if (pointType is not null)
                {
                    if (low.Type == typeof(object))
                        low = low.NewTypeAsExpression(pointType);
                    if (high.Type == typeof(object))
                        high = high.NewTypeAsExpression(pointType);
                }
            }

            return [low, high, (object)e.lowClosedExpression ?? e.lowClosed, (object)e.highClosedExpression ?? e.highClosed];
        }

        object?[] Contains(Contains e)
        {
            if (TranslateArgs(e.operand) is [{ } left, { } right, ..])
            {
                if (_typeResolver.GetListElementType(left.Type, throwError: false) is { } leftType)
                {
                    if (leftType != right.Type)
                    {
                        if (leftType.IsAssignableFrom(right.Type))
                            right = ChangeType(right, leftType, throwOnError: true);
                    }

                    return [left, right, e.GetPrecision()];
                }

                if (left.Type.IsCqlInterval(out _))
                {
                    return [left, right, e.GetPrecision()];
                }
            }

            throw this.NewExpressionBuildingException($"Contains expects two arguments, but got {e.operand.Length}");
        }

        object?[] Union(Union e)
        {
            if (TranslateArgs(e.operand) is [{ } left, { } right, ..])
            {
                if (_typeResolver.GetListElementType(left.Type, throwError: false) is { } leftListElemType
                    && _typeResolver.GetListElementType(right.Type, throwError: false) is { } rightListElemType)
                {
                    if (leftListElemType == rightListElemType)
                        return [left, right];

                    // The operands materialize as different element types (e.g. structurally
                    // equivalent tuple types whose elements need a conversion). Perform the
                    // union over a single element type: prefer the declared result type,
                    // falling back to either operand's type. Both operands must convert *to*
                    // that type - the check is directional because a symmetric compatibility
                    // check would accept operands for which only the reverse conversion
                    // exists. A union over IEnumerable<object> is not an option for
                    // tuple-typed elements, since the cast cannot survive the value-tuple
                    // lowering performed by the C# code generator (see #1354).
                    var declaredType = TypeFor(e, throwIfNotFound: false) is { } declared
                                       && _typeResolver.IsListType(declared)
                        ? declared
                        : null;

                    foreach (var unionType in (Type?[]) [declaredType, left.Type, right.Type])
                    {
                        if (unionType is null
                            || _typeResolver.GetListElementType(unionType, throwError: false) is not { } unionElemType)
                            continue;

                        if (!ElmTupleTypeUtility.CanConvertForUnionOperation(leftListElemType, unionElemType, _typeConverter)
                            || !ElmTupleTypeUtility.CanConvertForUnionOperation(rightListElemType, unionElemType, _typeConverter))
                            continue;

                        if (leftListElemType != unionElemType)
                            left = ChangeType(left, unionType, throwOnError: true);
                        if (rightListElemType != unionElemType)
                            right = ChangeType(right, unionType, throwOnError: true);

                        return [left, right];
                    }
                }

                if (left.Type.IsCqlInterval(out var leftPointType)
                    && right.Type.IsCqlInterval(out var rightPointType)
                    && ElmTupleTypeUtility.AreCompatibleForUnionOperation(leftPointType, rightPointType, _typeConverter))
                    return [left, right];
            }

            throw this.NewExpressionBuildingException($"Union expects two arguments of the same list or interval type.");
        }
    }

    /// <summary>
    /// Builds the interval denoted by an interval selector whose boundaries are both untyped
    /// nulls. Its point type is <c>Any</c>, which none of the <see cref="ICqlOperators"/>
    /// Interval factory overloads accept, so the interval is constructed directly.
    /// </summary>
    private CodeExpression AnyPointInterval(Interval e) =>
        new CodeNew(
            ReflectionUtility.ConstructorOf(() => new CqlInterval<object>(null, null, (bool?)null, (bool?)null)),
            new CodeConstant(null, typeof(object)),
            new CodeConstant(null, typeof(object)),
            TranslateArg((object?)e.lowClosedExpression ?? e.lowClosed),
            TranslateArg((object?)e.highClosedExpression ?? e.highClosed));

    /// <summary>
    /// Builds the ratio denoted by a ratio selector. Its numerator and denominator are quantity
    /// selectors, which the CQL specification requires to be present (Appendix B, Types, "Ratio":
    /// "The numerator and denominator elements must be present (i.e. can not be null)").
    /// </summary>
    private CodeExpression Ratio(Ratio e) =>
        new CodeNew(
            ReflectionUtility.ConstructorOf(() => new CqlRatio(null, null)),
            TranslateArg(e.numerator),
            TranslateArg(e.denominator));

    /// <summary>
    /// Returns whether the type is one of the point types supported by the
    /// <see cref="ICqlOperators"/> Interval factory overloads.
    /// </summary>
    private bool IsIntervalPointType(Type type)
    {
        if (type == typeof(object))
            return false;

        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying == typeof(int)
               || underlying == typeof(long)
               || underlying == typeof(decimal)
               || type == _typeResolver.QuantityType
               || type == _typeResolver.DateType
               || type == _typeResolver.DateTimeType
               || type == _typeResolver.TimeType;
    }

    /// <summary>
    /// When an interval's ELM point type is a choice, returns the single choice alternative
    /// that is a valid interval point type, or <see langword="null"/> when there is none or
    /// more than one.
    /// </summary>
    private Type? SingleIntervalPointTypeFromChoice(Interval e)
    {
        if (e.resultTypeSpecifier is not IntervalTypeSpecifier
            {
                pointType: ChoiceTypeSpecifier { choice: { Length: > 0 } alternatives }
            })
            return null;

        Type? single = null;
        foreach (var alternative in alternatives)
        {
            var type = TypeFor(alternative, throwIfNotFound: false);
            if (type is null || !IsIntervalPointType(type))
                continue;

            if (single is not null && single != type)
                return null;

            single = type;
        }

        return single;
    }

    /// <summary>
    /// No-op. The old builder aggregated an <c>IExpressionMutator</c> list here, but that list
    /// was always empty (the hook was never used), so the IR port drops it and simply returns
    /// the expression.
    /// </summary>
    protected CodeExpression? Mutate(Element op, CodeExpression? expression) =>
        expression;
}

#endregion

file static class LocalExtensions
{
    public static Type? GetListElementCqlIntervalPointType(
        this TypeResolver typeResolver,
        Type type) =>
        typeResolver.GetListElementType(type, throwError: false) is { } elementType
        && elementType.IsCqlInterval(out var pointType)
            ? pointType
            : null;
}
