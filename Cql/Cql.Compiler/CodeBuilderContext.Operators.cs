/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Abstractions.Infrastructure;
using Hl7.Cql.Compiler.Uncertainty;
using Hl7.Cql.Elm;
using Hl7.Cql.Operators;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.Compiler;

using Convert = System.Convert;
using TypeSpecifier = Hl7.Cql.Elm.TypeSpecifier;

/// <summary>
/// The ELM operators (arithmetic, comparison, messaging, interval, nullological and type
/// operators, plus the ChangeType helpers).
/// </summary>
partial class CodeBuilderContext
{
    #region ArithmeticOperators

    private const string Int32MaxPlusOneAsString = "2147483648";
    private const string Int64MaxPlusOneAsString = "9223372036854775808";

    private CodeExpression NegateLiteral(Negate e, Literal literal)
    {
        // The minimum of Integer and of Long can be written as Negate over a literal that holds
        // the digits alone: -2147483648 as Negate(2147483648), -9223372036854775808L as
        // Negate(9223372036854775808). The digits are one above the maximum of the type, so the
        // literal has no value of its own; the pair is the minimum.
        var literalType = TypeFor(literal);
        if (literalType == typeof(int?) && literal.value == Int32MaxPlusOneAsString)
            return new CodeConstant(int.MinValue, typeof(int));

        if (literalType == typeof(long?) && literal.value == Int64MaxPlusOneAsString)
            return new CodeConstant(long.MinValue, typeof(long));

        return BindCqlOperator(nameof(ICqlOperators.Negate), e.operand);
    }

    private CodeExpression Negate(Negate e)
    {
        if (e.operand is Literal literal)
            return NegateLiteral(e, literal);

        return BindCqlOperator(nameof(ICqlOperators.Negate), e.operand);
    }

    #endregion

    #region ComparisonOperators

    protected CodeExpression Equivalent(Equivalent eqv)
    {
        if (TranslateArgs(eqv.operand) is [{ } left, { } right]
            && _typeResolver.GetListElementType(left.Type, throwError: false) is { } leftType
            && _typeResolver.GetListElementType(right.Type, throwError: false) is { } rightType
            && leftType != rightType)
        {
            // This appears in the CQL tests:
            //  { 'a', 'b', 'c' } ~ { 1, 2, 3 } = false
            return new CodeConstant(false, typeof(bool?));
        }

        return BindCqlOperator(nameof(ICqlOperators.Equivalent), GetBindArgs(eqv));
    }

    #endregion

    #region ErrorsAndMessaging

    private CodeExpression Message(Message e)
    {
        var condition = TranslateArg(e.condition!);

        var source = TranslateArg(e.source!);
        var code = TranslateArg(e.code!);
        var severity = TranslateArg(e.severity!);
        var message = TranslateArg(e.message!);

        if (source is CodeConstant { Value: null } constant)
        {
            // create an explicit "null as object" so the generic type can be inferred in source code.
            // NOTE(phase4): ported as-is — constant.Type == constant.Type trivially, so
            // NewAssignToTypeExpression short-circuits on the exact-type check and this is a
            // no-op (source is reassigned to the same instance). Kept faithful to the old code.
            source = constant.NewAssignToTypeExpression(constant.Type);
        }

        var call = BindCqlOperator(nameof(ICqlOperators.Message), source, code, severity, message);
        if (condition.Type.IsNullableValueType(out _))
        {
            condition = condition.Coalesce();
        }

        return new CodeConditional(condition, call, source, call.Type);
    }

    #endregion

    #region IntervalOperators

    protected CodeExpression? Includes(Includes e)
    {
        var left = TranslateArg(e.operand![0]);
        var right = TranslateArg(e.operand![1]);
        if (_typeResolver.IsListType(left.Type))
        {
            var leftElementType = _typeResolver.GetListElementType(left.Type);
            if (_typeResolver.IsListType(right.Type))
            {
                // Reading left.Type here was a long-standing copy-paste bug (#1342) that made
                // this mismatch check compare the left element type against itself, so it
                // could never fire.
                var rightElementType = _typeResolver.GetListElementType(right.Type);
                if (leftElementType != rightElementType)
                    throw this.NewExpressionBuildingException(
                        $"Includes: the list operands' element types differ ({leftElementType} vs {rightElementType}).");
                return BindCqlOperator(nameof(ICqlOperators.ListIncludesList), left, right);
            }

            if (leftElementType != right.Type)
                throw this.NewExpressionBuildingException();
            return BindCqlOperator(nameof(ICqlOperators.ListIncludesElement), left, right);
        }

        if (left.Type.IsCqlInterval(out var leftPointType))
        {
            if (right.Type.IsCqlInterval(out var pointType))
            {
                var precision = ((IGetPrecision)e).GetPrecision();
                return BindCqlOperator(nameof(ICqlOperators.IntervalIncludesInterval), left, right, precision);
            }
            else
            {
                var precision = ((IGetPrecision)e).GetPrecision();
                return BindCqlOperator(nameof(ICqlOperators.IntervalIncludesElement), left, right, precision);
            }
        }

        throw new NotImplementedException().WithContext(this);
    }

    protected CodeExpression IncludedIn(IncludedIn e)
    {
        var left = TranslateArg(e.operand![0]);
        var right = TranslateArg(e.operand![1]);
        if (_typeResolver.IsListType(left.Type))
        {
            var leftElementType = _typeResolver.GetListElementType(left.Type);
            if (_typeResolver.IsListType(right.Type))
            {
                // Reading left.Type here was the same copy-paste bug (#1342) as in Includes()
                // above — the mismatch check could never fire.
                var rightElementType = _typeResolver.GetListElementType(right.Type);
                if (leftElementType != rightElementType)
                    throw this.NewExpressionBuildingException(
                        $"IncludedIn: the list operands' element types differ ({leftElementType} vs {rightElementType}).");
                return BindCqlOperator(nameof(ICqlOperators.ListIncludesList), right, left);
            }

            if (leftElementType != right.Type)
                throw this.NewExpressionBuildingException();
            return BindCqlOperator(nameof(ICqlOperators.ListIncludesElement), right, left);
        }

        if (left.Type.IsCqlInterval(out var leftPointType) && right.Type.IsCqlInterval(out var rightPointType))
        {
            var precision = ((IGetPrecision)e).GetPrecision();
            return BindCqlOperator(nameof(ICqlOperators.IntervalIncludesInterval), right, left, precision);
        }

        if (right.Type.IsCqlInterval(out var pointType))
        {
            var precision = ((IGetPrecision)e).GetPrecision();
            if (left.Type != pointType)
                throw this.NewExpressionBuildingException();
            return BindCqlOperator(nameof(ICqlOperators.IntervalIncludesElement), right, left, precision);
        }

        throw new NotImplementedException().WithContext(this);
    }

    protected CodeExpression? ProperIncludes(ProperIncludes e)
    {
        var left = TranslateArg(e.operand![0]);
        var right = TranslateArg(e.operand![1]);
        if (left.Type.IsCqlInterval(out var leftPointType))
        {
            var precision = ((IGetPrecision)e).GetPrecision();
            if (right.Type.IsCqlInterval(out var rightPointType))
            {
                return BindCqlOperator(nameof(ICqlOperators.IntervalProperlyIncludesInterval), left, right, precision);
            }

            return BindCqlOperator(nameof(ICqlOperators.IntervalProperlyIncludesElement), left, right, precision);
        }

        if (_typeResolver.IsListType(left.Type))
        {
            if (_typeResolver.IsListType(right.Type))
            {
                return BindCqlOperator(nameof(ICqlOperators.ListProperlyIncludesList), left, right);
            }

            return BindCqlOperator(nameof(ICqlOperators.ListProperlyIncludesElement), left, right);
        }

        throw new NotImplementedException().WithContext(this);
    }


    protected CodeExpression? ProperIncludedIn(ProperIncludedIn e)
    {
        var left = TranslateArg(e.operand![0]);
        var right = TranslateArg(e.operand![1]);
        if (left.Type.IsCqlInterval(out var leftPointType))
        {
            if (right.Type.IsCqlInterval(out var rightPointType))
            {
                var precision = ((IGetPrecision)e).GetPrecision();
                return BindCqlOperator(nameof(ICqlOperators.IntervalProperlyIncludesInterval), right, left, precision);
            }
        }
        else if (_typeResolver.IsListType(left.Type))
        {
            var leftElementType = _typeResolver.GetListElementType(left.Type);
            if (_typeResolver.IsListType(right.Type))
            {
                var rightElementType = _typeResolver.GetListElementType(right.Type);
                if (leftElementType != rightElementType)
                    throw this.NewExpressionBuildingException();
                return BindCqlOperator(nameof(ICqlOperators.ListProperlyIncludesList), right, left);
            }
        }
        else if (right.Type.IsCqlInterval(out var rightPointType))
        {
            var precision = ((IGetPrecision)e).GetPrecision();
            return BindCqlOperator(nameof(ICqlOperators.IntervalProperlyIncludesElement), right, left, precision);
        }

        throw new NotImplementedException().WithContext(this);
    }

    private CodeExpression? ProperIn(ProperIn e)
    {
        var element = TranslateArg(e.operand![0]);
        var intervalOrList = TranslateArg(e.operand![1]);
        if (intervalOrList.Type.IsCqlInterval(out var pointType))
        {
            var precision = ((IGetPrecision)e).GetPrecision();
            return BindCqlOperator(nameof(ICqlOperators.IntervalProperlyIncludesElement), intervalOrList, element, precision);
        }

        if (_typeResolver.IsListType(intervalOrList.Type))
        {
            return BindCqlOperator(nameof(ICqlOperators.ListProperlyIncludesElement), intervalOrList, element);
        }

        throw new NotImplementedException().WithContext(this);
    }

    protected CodeExpression? ProperContains(ProperContains e)
    {
        var left = TranslateArg(e.operand![0]);
        var right = TranslateArg(e.operand![1]);
        if (_typeResolver.IsListType(left.Type))
        {
            var leftElementType = _typeResolver.GetListElementType(left.Type);
            if (_typeResolver.IsListType(right.Type))
            {
                var rightElementType = _typeResolver.GetListElementType(right.Type);
                if (leftElementType != rightElementType)
                    throw this.NewExpressionBuildingException();
                return BindCqlOperator(nameof(ICqlOperators.ListProperlyIncludesList), left, right);
            }

            if (leftElementType != right.Type)
                throw this.NewExpressionBuildingException();
            return BindCqlOperator(nameof(ICqlOperators.ListProperlyIncludesElement), left, right);
        }

        if (left.Type.IsCqlInterval(out var leftPointType))
        {
            if (leftPointType != right.Type)
                throw this.NewExpressionBuildingException();
            var precision = ((IGetPrecision)e).GetPrecision();
            return BindCqlOperator(nameof(ICqlOperators.IntervalProperlyIncludesElement), left, right, precision);
        }

        throw new NotImplementedException().WithContext(this);
    }

    #endregion

    #region NullologicalOperators

    protected CodeExpression Coalesce(Coalesce ce)
    {
        var operands = TranslateArgs(ce.operand);

        if (operands.Length == 1 && _typeResolver.IsListType(operands[0].Type))
            return BindCqlOperator(nameof(ICqlOperators.Coalesce), operands[0]);

        var distinctOperandTypes = operands
                                   .Select(op => op.Type)
                                   .Distinct()
                                   .ToArray();
        if (distinctOperandTypes.Length != 1)
            throw this.NewExpressionBuildingException("All operand types should match when using Coalesce");

        var type = operands[0].Type;
        if (type.IsValueType && !type.IsNullableValueType(out _))
            throw new NotSupportedException("Coalesce on value types is not defined.");

        if (operands.Length == 1)
            return operands[0];

        CodeExpression coalesce = new CodeBinary(CodeBinaryOp.Coalesce, operands[0], operands[1]);
        for (int i = 2; i < operands.Length; i++)
        {
            coalesce = new CodeBinary(CodeBinaryOp.Coalesce, coalesce, operands[i]);
        }

        return coalesce;
    }

    protected CodeExpression IsNull(IsNull isn)
    {
        var operand = TranslateArg(isn.operand!);
        while (true)
        {
            // NOTE(phase4): the old code unwrapped two distinct node shapes that both represent
            // a cast to object — the custom ElmAsExpression node and a raw
            // UnaryExpression(Convert/ConvertChecked/TypeAs). The IR collapses both into CodeCast
            // (see its doc comment), so a single check here covers what used to be two separate
            // loop iterations in the Expression-based pipeline.
            if (operand is CodeCast { Type: var asType } cast && asType == typeof(object))
            {
                operand = cast.Operand;
                continue;
            }

            // An uncertainty is null as an object when it is null itself.
            if (operand is CodeInvoke { Method.Name: nameof(ICqlOperators.UncertainToAny), Arguments: [var uncertain] })
            {
                operand = uncertain;
                continue;
            }

            break;
        }

        if (operand.Type.IsValueType && operand.Type.IsNullableValueType(out _) == false)
            return new CodeConstant(false, typeof(bool?));


        var compare = new CodeBinary(CodeBinaryOp.Equal, operand, new CodeConstant(null, operand.Type));
        return compare;
    }

    #endregion

    #region Type Operators

    protected CodeExpression As(As @as) //@ TODO: Cast - As
    {
        var castKind = @as.strict ? CodeCastKind.Cast : CodeCastKind.As;

        if (@as.operand is List list)
        {
            using (PushElement(list))
            {
                // create new ListType[0]; instead of new object[0] as IEnumerable<object> as IEnumerable<ListType>;
                if ((list.element?.Length ?? 0) == 0)
                {
                    var type = TypeFor(@as.asTypeSpecifier!)!;
                    if (_typeResolver.IsListType(type))
                    {
                        var listElementType = _typeResolver.GetListElementType(type) ??
                                              throw this.NewExpressionBuildingException(
                                                  $"{type} was expected to be a list type.");
                        var newArray = new CodeNewArrayBounds(listElementType, new CodeConstant(0, typeof(int)));
                        return new CodeCast(newArray, type, castKind);
                    }
                    else if (type == _typeResolver.AnyType) // handles untyped empty lists whose type is Any
                    {
                        var newArray = new CodeNewArrayBounds(_typeResolver.AnyType, new CodeConstant(0, typeof(int)));
                        return new CodeCast(newArray, type, castKind);
                    }

                    throw this.NewExpressionBuildingException(
                        "Cannot use as operator on a list if the as type is not also a list type.");
                }
            }
        }

        // asTypeSpecifier is an expression with its own resulttypespecifier that actually contains the real type
        if (@as.asTypeSpecifier != null)
        {
            using (PushElement(@as.asTypeSpecifier))
            {
                if (@as.operand is Null)
                {
                    var type = TypeFor(@as.asTypeSpecifier!)!;
                    var defaultExpression = new CodeDefault(type);
                    return new CodeCast(defaultExpression, type, castKind);
                }
                else
                {
                    var type = TypeFor(@as.asTypeSpecifier!)!;
                    var operand = TranslateArg(@as.operand!);
                    if (AsOfKnownType(operand, type, castKind, @as) is { } known)
                        return known;

                    var converted = ChangeType(operand, type, out var typeConversion, considerSafeUpcast: true);
                    if (typeConversion != TypeConversion.OperatorConvert && AsListOfElements(operand, @as.asTypeSpecifier, type, castKind) is { } listOfElements)
                        return listOfElements;

                    switch (typeConversion)
                    {
                        case TypeConversion.NoMatch:
                            // log an unsafe cast
                            _logger.LogWarning(
                                FormatMessage(
                                    $"{operand.Type.ToCSharpString(Defaults.TypeCSharpFormat)} as {type.ToCSharpString(Defaults.TypeCSharpFormat)} will always result in null.",
                                    @as.operand));
                            return new CodeDefault(type);

                        case TypeConversion.OperatorConvert:
                            return converted;

                        case TypeConversion.ExpressionTypeAs:
                        default:
                            // NOTE(phase4): ported as-is — an operand of the type itself was returned
                            // above, but ExactType also comes back for a constant ChangeType retyped
                            // (there is no case label for it above), which falls into the default arm
                            // and still wraps in a cast/as node built from the original operand,
                            // rather than returning converted directly.
                            return new CodeCast(operand, type, castKind);
                    }
                }
            }
        }

        {
            if (string.IsNullOrWhiteSpace(@as.asType.Name))
                throw this.NewExpressionBuildingException("The 'as' operator has no type name.");

            if (@as.operand is null)
                throw this.NewExpressionBuildingException("Operand cannot be null");

            var type = ResolveElmType(@as.asType.Name!)
                       ?? throw this.NewExpressionBuildingException($"Cannot resolve type {@as.asType.Name}");

            var operand = TranslateArg(@as.operand);
            if (AsOfKnownType(operand, type, castKind, @as) is { } known)
                return known;

            if (!type.IsAssignableTo(operand.Type))
            {
                _logger.LogWarning(FormatMessage(
                                       $"Potentially unsafe cast from {operand.Type.ToCSharpString(Defaults.TypeCSharpFormat)} to type {type.ToCSharpString(Defaults.TypeCSharpFormat)}",
                                       @as.operand));
            }

            return new CodeCast(operand, type, castKind);
        }
    }

    /// <summary>
    /// <c>x as T</c> where the static type of <paramref name="operand"/> decides the result:
    /// <paramref name="operand"/> itself when it already has type <paramref name="type"/>, the value
    /// it upcasts when that has the type, and on a narrowed variable what <see cref="AsOfNarrowed"/>
    /// makes of it; <see langword="null"/> when the cast is translated as usual.
    /// </summary>
    /// <remarks>
    /// The upcast is typically to the ELM type of the operand, a choice, when the value's own type is
    /// one of its alternatives: <c>choice.low</c> is a <c>Choice&lt;DateTime, Quantity&gt;</c> in the
    /// ELM, and a <see cref="CqlQuantity"/> within the branch that narrows <c>choice</c> to an
    /// <c>Interval&lt;Quantity&gt;</c>.
    /// </remarks>
    private CodeExpression? AsOfKnownType(CodeExpression operand, Type type, CodeCastKind castKind, Element element) =>
        operand.Type == type
            ? operand
            : operand is CodeCast { Kind: CodeCastKind.Cast, Operand: var upcast } cast
              && upcast.Type == type
              && cast.Type.IsAssignableFrom(upcast.Type)
                ? upcast
                : AsOfNarrowed(operand, type, castKind, element);

    // A cast to a list type, which ICqlOperators.AsList decides by the elements of the list: a list that was created
    // with another element type, such as the List<Any> of { null }, can be a list of the type it is cast to. A list of
    // a choice resolves to the same .NET type as List<Any> and keeps the .NET cast; null when the cast is not to a
    // list type this applies to.
    private CodeExpression? AsListOfElements(CodeExpression operand, TypeSpecifier specifier, Type type, CodeCastKind castKind)
    {
        if (specifier is not ListTypeSpecifier list
            || ContainsChoice(list.elementType)
            || _typeResolver.GetListElementType(type) is not { } elementType)
            return null;

        var methodName = castKind == CodeCastKind.Cast ? nameof(ICqlOperators.CastAsList) : nameof(ICqlOperators.AsList);
        var call = _cqlOperatorsBinder.BindToMethod(methodName, [operand], [elementType]);
        return call.Type == type ? call : new CodeCast(call, type, CodeCastKind.Cast);
    }

    protected CodeExpression Is(Is @is) // @TODO: Cast - Is
    {
        var op = TranslateArg(@is.operand!);
        var isTracked = ShapeOf(@is.operand) is not null;
        Type? type = null;
        if (@is.isTypeSpecifier != null)
        {
            if (@is.isTypeSpecifier is ChoiceTypeSpecifier choice)
            {
                var firstChoiceType = TypeFor(choice.choice[0], false) ??
                                      throw this.NewExpressionBuildingException("Could not resolve type for Is expression");

                CodeExpression result = ChoiceTypeTest(op, choice.choice[0], firstChoiceType, isTracked);
                for (int i = 1; i < choice.choice.Length; i++)
                {
                    var cti = TypeFor(choice.choice[i], false) ??
                              throw this.NewExpressionBuildingException("Could not resolve type for Is expression");

                    var ie = ChoiceTypeTest(op, choice.choice[i], cti, isTracked);
                    // NOTE(phase4): the old code used Expression.Or (a non-short-circuiting
                    // logical OR). The IR only models the short-circuiting form (OrElse); since
                    // both operands are type tests with no side effects, either a CodeTypeIs or a
                    // call to ICqlOperators.Is, OrElse is observably identical here.
                    result = new CodeBinary(CodeBinaryOp.OrElse, result, ie);
                }

                var ta = result.NewTypeAsExpression<bool?>();
                return ta;
            }

            type = TypeFor(@is.isTypeSpecifier, false) ??
                   throw this.NewExpressionBuildingException($"Could not resolve type for Is expression");
        }
        else if (!string.IsNullOrWhiteSpace(@is.isType?.Name))
        {
            type = ResolveElmType(@is.isType.Name) ??
                   throw this.NewExpressionBuildingException($"Could not resolve type {@is.isType.Name}");
        }

        if (type == null)
            throw this.NewExpressionBuildingException(
                $"Could not identify Is type specifer via {nameof(@is.isTypeSpecifier)} or {nameof(@is.isType)}.");

        var isExpression = TypeTest(op, @is.isTypeSpecifier, type, isTracked);
        var nullable = isExpression.NewTypeAsExpression<bool?>();
        return nullable;
    }

    // A type test of operand for type, the .NET type that specifier resolves to (specifier is null for a type given
    // by name). See NeedsCqlSubtypeTest for the types that ICqlOperators.Is tests. An operand that can hold an
    // uncertainty is tested for the type with and without one, because an uncertainty is an Integer.
    private CodeExpression TypeTest(CodeExpression operand, TypeSpecifier? specifier, Type type, bool canHoldUncertainty) =>
        NeedsCqlSubtypeTest(specifier)
            ? _cqlOperatorsBinder.BindToMethod(nameof(ICqlOperators.Is), [operand], [type])
            : canHoldUncertainty && UncertainTypeTest(operand, type) is { } test
                ? test
            : operand.NewTypeIsExpression(type);

    // A list type, and an interval type with Any in it such as Interval<Any>, are tested with ICqlOperators.Is.
    // It applies the CQL subtype rules, where a .NET type test fails for a CqlInterval<int?> tested as a
    // CqlInterval<object>, because generic classes are not covariant, nor is IEnumerable<T> for a value type. And it
    // tests a list by its elements, where a .NET type test sees only the type the list was created with: a
    // List<Choice<Integer, String>> that holds Integers is a List<Integer>.
    // Every other type keeps the .NET type test, and so does a list of a choice, which resolves to the same .NET type
    // as List<Any>. The decision is made on the ELM type, not on the .NET type it resolves to, for that reason.
    // A narrowing test in an if or case condition (NarrowingTest) leaves these types to this test as well.
    private static bool NeedsCqlSubtypeTest(TypeSpecifier? specifier) =>
        specifier switch
        {
            ListTypeSpecifier list => !ContainsChoice(list.elementType),
            IntervalTypeSpecifier interval => ContainsAny(interval.pointType),
            _ => false,
        };

    private static bool ContainsChoice(TypeSpecifier? specifier) =>
        specifier switch
        {
            ChoiceTypeSpecifier => true,
            ListTypeSpecifier list => ContainsChoice(list.elementType),
            IntervalTypeSpecifier interval => ContainsChoice(interval.pointType),
            _ => false,
        };

    private static bool ContainsAny(TypeSpecifier? specifier) =>
        specifier switch
        {
            NamedTypeSpecifier named => named.name == SystemTypes.AnyType.name,
            ListTypeSpecifier list => ContainsAny(list.elementType),
            IntervalTypeSpecifier interval => ContainsAny(interval.pointType),
            _ => false,
        };

    // A Boolean type test for one alternative of a choice, to combine with OrElse. ICqlOperators.Is returns a
    // nullable Boolean that is never null.
    private CodeExpression ChoiceTypeTest(CodeExpression operand, TypeSpecifier specifier, Type type, bool canHoldUncertainty)
    {
        var test = TypeTest(operand, specifier, type, canHoldUncertainty);
        return test.Type == typeof(bool?)
            ? new CodeBinary(CodeBinaryOp.Equal, test, new CodeConstant(true, typeof(bool?)))
            : test;
    }

    #endregion

    #region Conditionals and literals

    protected CodeExpression Case(Case ce)
    {
        if (CaseAsTypeSwitch(ce) is { } typeSwitch)
            return typeSwitch;

        //[{ when1, then1 }, { when2, then2}, { when3, then3 }]
        // when1 ? then 1 : (when2 ? then 2 : (when3 ? then 3 : else }
        if (ce.caseItem?.Length > 0 && ce.@else != null)
        {
            var elseThen = TranslateArg(ce.@else!);
            var cases = new List<(CodeExpression When, CodeExpression Then)>();

            if (ce.comparand != null)
            {
                var comparand = TranslateArg(ce.comparand);

                foreach (var caseItem in ce.caseItem)
                {
                    var caseWhen = TranslateArg(caseItem.when!);
                    var caseWhenEquality = BindCqlOperator(nameof(ICqlOperators.Equal), [comparand, caseWhen]).Coalesce();
                    var caseThen = TranslateArg(caseItem.then!);

                    if (caseThen.Type != elseThen.Type)
                        caseThen = caseThen.NewAssignToTypeExpression(elseThen.Type);

                    cases.Add((caseWhenEquality, caseThen));
                }
            }
            else
            {
                foreach (var caseItem in ce.caseItem)
                {
                    var caseWhen = TranslateArg(caseItem.when!);
                    var caseThen = TranslateArg(caseItem.then!);

                    if (caseThen.Type != elseThen.Type)
                        caseThen = caseThen.NewAssignToTypeExpression(elseThen.Type);

                    if (caseWhen.Type.IsNullableValueType(out _))
                    {
                        caseWhen = caseWhen.Coalesce();
                    }

                    cases.Add((caseWhen, caseThen));
                }
            }

            return new CodeIfChain(cases, elseThen, elseThen.Type);
        }

        throw this.NewExpressionBuildingException("Invalid case expression.  At least 1 case and an else must be present.");
    }

    protected CodeExpression If(If @if)
    {
        if (IfAsTypeSwitch(@if) is { } typeSwitch)
            return typeSwitch;

        var rc = TranslateArg(@if.condition!);
        var condition = rc.Coalesce();
        var then = TranslateArg(@if.then!);
        if (@if.@else != null)
        {
            var @else = TranslateArg(@if.@else!);
            if (then.Type.IsValueType)
            {
                @else = HandleNullable(@else, then.Type);
            }

            if (then.Type != @else.Type)
            {
                // In fact, this is allowed, but since this would be handled using type "object" at runtime
                // (since the CLR does not support discriminated unions), we will throw an exception here.
                // We could also optimize by first trying whether the arguments are convertible to each other,
                // since that would catch quite a few cases (mostly the if .... then X else List<X> cases),
                // which are common.
                throw this.NewExpressionBuildingException(
                    $"The If expression at {@if.locator} produces two branches with different types.");
                // then = Expression.Convert(then, typeof(object));
                // @else = Expression.Convert(@else, typeof(object));
            }

            var ifThenElse = new CodeConditional(condition, then, @else, then.Type);

            return ifThenElse;
        }

        var @false = new CodeConstant(null, typeof(object)).NewAssignToTypeExpression(then.Type);
        var ifThen = new CodeConditional(condition, then, @false, then.Type);
        return ifThen;
    }

    protected CodeExpression List(List list)
    {
        if (list.resultTypeSpecifier == null)
            throw this.NewExpressionBuildingException($"List is missing a result type specifier.");
        if (list.resultTypeSpecifier is ListTypeSpecifier listTypeSpecifier)
        {
            var elementType = TypeFor(listTypeSpecifier.elementType, UncertaintyShape.ElementOf(ShapeOf(list)))!;
            var elements = TranslateArgs(list.element);
            if (!elementType.IsNullableValueType(out _) && elements.Any(exp => exp.Type.IsNullableValueType(out _)))
            {
                for (int i = 0; i < elements.Length; i++)
                {
                    elements[i] = HandleNullable(elements[i], elementType);
                }
            }

            for (int i = 0; i < elements.Length; i++)
            {
                if (elements[i].Type != elementType)
                {
                    elements[i] = elements[i].NewTypeAsExpression(elementType);
                }
            }

            // NOTE(phase4): ported as-is — TranslateArgs never returns null, so the null-check
            // below (and the NewArrayBounds fallback it guards) is dead code in both the old and
            // new pipelines.
            CodeExpression array;
            if (elements != null)
            {
                array = new CodeNewArray(elementType, elements);
            }
            else
            {
                array = new CodeNewArrayBounds(elementType, new CodeConstant(0, typeof(int)));
            }

            return array;
        }

        throw this.NewExpressionBuildingException($"List is the wrong type");
    }

    protected CodeExpression Literal(Literal lit)
    {
        var type = ResolveElmType(lit.valueType.Name) ?? throw this.NewExpressionBuildingException($"Cannot resolve type for {lit.valueType}");


        var (value, convertedType) = ConvertLiteral(lit, type);

        if (type.IsNullableValueType(out _))
        {
            var changed = new CodeConstant(value!, convertedType);
            var asNullable = changed.NewAssignToTypeExpression(type);
            return asNullable;
        }

        return new CodeConstant(value, convertedType);
    }

    protected (object?, Type) ConvertLiteral(Literal lit, Type? type) //@ TODO: Cast - ConvertLiteral
    {
        if (type == null)
            throw new NotImplementedException().WithContext(this);

        if (type.IsNullableValueType(out var underlyingType))
        {
            if (string.IsNullOrWhiteSpace(lit.value))
                return (null, type);

            if (!typeof(IConvertible).IsAssignableFrom(underlyingType))
                throw new NotSupportedException("Only convertible types can be used for literals.");

            try
            {
                var converted = Convert.ChangeType(lit.value, underlyingType, CultureInfo.InvariantCulture); //@ TODO: Cast - ConvertLiteral
                return (converted, underlyingType);
            }
            catch (OverflowException)
            {
                return (null, type);
            }
        }

        if (type == typeof(string))
            return (lit.value, type);

        if (typeof(IConvertible).IsAssignableFrom(type))
        {
            var converted = Convert.ChangeType(lit.value, type, CultureInfo.InvariantCulture); //@ TODO: Cast - ConvertLiteral
            return (converted, type);
        }

        throw new NotSupportedException("Only convertible types can be used for literals.");
    }

    #endregion

    #region ChangeType

    private CodeExpression ChangeType(
        CodeExpression expr,
        TypeSpecifier? typeSpecifier,
        bool throwOnError = false,
        bool considerSafeUpcast = false) // @TODO: Cast - ChangeType
    {
        if (typeSpecifier is not null)
        {
            if (TypeFor(typeSpecifier, throwOnError) is { } resultType)
            {
                if (resultType != expr.Type)
                {
                    var typeAs = ChangeType(expr, resultType, out _, throwOnError, considerSafeUpcast);
                    return typeAs;
                }
            }
        }

        return expr;
    }


    private CodeExpression ChangeType(
        Element element,
        Type outputType,
        bool throwOnError = false,
        bool considerSafeUpcast = false)
        => ChangeType(
            TranslateArg(element),
            outputType,
            throwOnError,
            considerSafeUpcast); // @TODO: Cast - ChangeType

    private CodeExpression ChangeType(
        CodeExpression input,
        Type outputType,
        bool throwOnError = false,
        bool considerSafeUpcast = false) =>
        ChangeType(input, outputType, out _, throwOnError, considerSafeUpcast); // @TODO: Cast - ChangeType


    private CodeExpression ChangeType(
        CodeExpression input,
        Type outputType,
        out TypeConversion typeConversion,
        bool throwOnError = false,
        bool considerSafeUpcast = false) // @TODO: Cast - ChangeType
    {
        if (ChangeUncertainty(input, outputType) is { } changed)
        {
            typeConversion = TypeConversion.OperatorConvert;
            return changed;
        }

        // A covariant list conversion (IEnumerable<Derived> as IEnumerable<Base>) is only an
        // option between reference element types: IEnumerable<T> covariance does not apply to
        // value types, so a whole-list 'as' cast is null at runtime when the input element type
        // is a value type (an IEnumerable<int?> as IEnumerable<object>, which is how a
        // List<Integer> as List<Any> arrives here) or a compiler-generated tuple type, which the
        // C# code generator lowers to a value tuple. Such lists are converted element-wise below.
        bool isListConversionWithoutCovariance =
            _typeResolver.GetListElementType(input.Type, throwError: false) is { } inputListElemType
            && _typeResolver.GetListElementType(outputType, throwError: false) is { } outputListElemType
            && inputListElemType != outputListElemType
            && (inputListElemType.IsTupleBaseType()
                || outputListElemType.IsTupleBaseType()
                || (inputListElemType.IsValueType && !outputListElemType.IsValueType));

        if (!isListConversionWithoutCovariance)
        {
            var (expression, tc) = input.TryNewAssignToTypeExpression(outputType, false, considerSafeUpcast);
            if (tc != TypeConversion.NoMatch)
            {
                typeConversion = tc;
                return expression!;
            }
        }

        // tuples are not convertible.
        if (input.Type.IsAssignableTo(typeof(TupleBaseType)) || outputType.IsAssignableTo(typeof(TupleBaseType)))
        {
            // unless they're the same type.
            if (input.Type == outputType)
            {
                typeConversion = TypeConversion.ExactType;
                return input;
            }

            // Handle conversion between compatible TupleBaseType types that differ only in element types
            // (e.g. when an As expression converts {Id:Integer, Name:String} to {Id:Integer, Name:Any}).
            if (input.Type.IsAssignableTo(typeof(TupleBaseType)) && outputType.IsAssignableTo(typeof(TupleBaseType)))
            {
                var inputProps = input.Type.GetProperties();
                var outputProps = outputType.GetProperties();
                if (inputProps.Length == outputProps.Length)
                {
                    var bindings = new List<(MemberInfo Member, CodeExpression Value)>();
                    bool allMatched = true;
                    foreach (var outputProp in outputProps)
                    {
                        var inputProp = Array.Find(inputProps, p => p.Name == outputProp.Name);
                        if (inputProp is null)
                        {
                            allMatched = false;
                            break;
                        }

                        var inputAccess = new CodeProperty(input, inputProp);
                        var convertedValue = inputProp.PropertyType != outputProp.PropertyType
                            ? ChangeType(inputAccess, outputProp.PropertyType, considerSafeUpcast: true)
                            : (CodeExpression)inputAccess;
                        bindings.Add((outputProp, convertedValue));
                    }

                    if (allMatched)
                    {
                        typeConversion = TypeConversion.OperatorConvert;
                        var ctor = outputType.GetConstructor(Type.EmptyTypes)
                                   ?? throw this.NewExpressionBuildingException($"Tuple type {outputType} has no accessible parameterless constructor.");
                        var memberInit = new CodeMemberInit(new CodeNew(ctor), bindings);

                        // A freshly constructed tuple is never null; skip the null guard.
                        if (input is CodeMemberInit or CodeNew)
                            return memberInit;

                        // A null tuple converts to null rather than to a tuple whose elements
                        // are all null; without this check property accesses in the bindings
                        // would throw when evaluated against a null input (see #1354).
                        var isNull = new CodeBinary(CodeBinaryOp.Equal, input, new CodeConstant(null, input.Type));
                        var nullResult = new CodeConstant(null, outputType);
                        return new CodeConditional(isNull, nullResult, memberInit, outputType);
                    }
                }
            }

            typeConversion = TypeConversion.NoMatch;
            throwCannotCastIfNoMatch(typeConversion);
            return input;
        }

        if (_typeResolver.IsListType(input.Type)
            && _typeResolver.IsListType(outputType))
        {
            var inputElementType = _typeResolver.GetListElementType(input.Type, true)!;
            var outputElementType = _typeResolver.GetListElementType(outputType, true)!;
            var lambdaParameter = new CodeLocal(inputElementType, TypeNameToIdentifier(inputElementType, this));
            var lambdaBody = ChangeType(lambdaParameter, outputElementType, out typeConversion, throwOnError: true);
            var lambda = new CodeLambda([lambdaParameter], lambdaBody);
            var select = BindCqlOperator(nameof(ICqlOperators.Select), input, lambda);

            // The element-wise Select is the conversion: callers such as the As handler must
            // use it rather than fall back to a type-as cast on the whole list, which is null at
            // runtime for the element types listed above.
            if (isListConversionWithoutCovariance)
                typeConversion = TypeConversion.OperatorConvert;

            return select;
        }

        Type toType = TryCorrectQiCoreBindingError(input.Type, outputType, out var correctedTo)
                          ? correctedTo!
                          : outputType;
        _cqlOperatorsBinder.TryConvert(input, toType, out (CodeExpression arg, TypeConversion conversion) tryConvert);
        typeConversion = tryConvert.conversion;
        throwCannotCastIfNoMatch(tryConvert.conversion);
        return tryConvert.arg;

        void throwCannotCastIfNoMatch(TypeConversion result)
        {
            if (result == TypeConversion.NoMatch && throwOnError)
                throw this.NewExpressionBuildingException($"Cannot convert {input.Type} to {outputType}.");
        }
    }

    #endregion
}
