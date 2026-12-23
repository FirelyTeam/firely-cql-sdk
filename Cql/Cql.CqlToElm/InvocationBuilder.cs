/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{


    /// <summary>
    /// Builds the implicit casts described in the CQL spec. Given the type of the parameter and an expression
    /// representing the argument at the call site, this class will the necessary chain of nested expressions
    /// to implement the implicit casts.
    ///
    /// See https://cql.hl7.org/03-developersguide.html#conversion-precedence
    /// </summary>
    internal class InvocationBuilder
    {
        public IModelProvider Provider { get; }
        public CoercionProvider CoercionProvider { get; }
        public ElmFactory ElmFactory { get; }
        public MessageProvider Messaging { get; }

        public InvocationBuilder(IModelProvider provider,
            CoercionProvider coercionProvider,
            ElmFactory elmFactory,
            MessageProvider messaging)
        {
            Provider = provider;
            CoercionProvider = coercionProvider;
            ElmFactory = elmFactory;
            Messaging = messaging;
        }

        /// <summary>
        /// Invokes a system function.
        /// </summary>
        /// <param name="systemFunction">The system function to invoke.</param>
        /// <param name="arguments">The arguments to invoke.</param>
        /// <returns>The invocation of this system function.</returns>
        internal Expression Invoke(SystemFunction systemFunction, params Expression[] arguments)
        {
            var result = MatchSignature(systemFunction, arguments);
            var newArguments = result.Arguments
                .Select(cr => cr.Result)
                .ToArray();
            var expression = CreateNode(systemFunction, null, result, newArguments);
            if (!result.Compatible)
            {
                return Failed(expression, result, arguments);
            }
            else
            {
                expression = systemFunction.Validate(expression);
                var newResultType = ReplaceGenericType(systemFunction.resultTypeSpecifier, result.GenericInferences);
                return expression
                    .WithResultType(newResultType);
            }
        }

        /// <summary>
        /// Invokes an overloaded function.
        /// </summary>
        /// <param name="overloadedFunction">The overloaded function to invoke.</param>
        /// <param name="arguments">The arguments to invoke.</param>
        /// <returns>The invocation of the best-matching overload.</returns>
        internal Expression Invoke(OverloadedFunctionDef overloadedFunction, params Expression[] arguments) =>
            Invoke(overloadedFunction, writtenName: null, arguments);

        /// <summary>
        /// Invokes an overloaded function that the author called by another name, such as the method <c>exclude</c>
        /// that stands for <c>Except</c>: a call that does not resolve names the function as the author wrote it.
        /// </summary>
        /// <param name="overloadedFunction">The overloaded function to invoke.</param>
        /// <param name="writtenName">The name the author wrote the call with, or <see langword="null"/> to name the call by the overloads.</param>
        /// <param name="arguments">The arguments to invoke.</param>
        /// <returns>The invocation of the best-matching overload.</returns>
        internal Expression Invoke(OverloadedFunctionDef overloadedFunction, string? writtenName, Expression[] arguments)
        {
            var result = MatchSignature(overloadedFunction, arguments);
            if (writtenName is not null && !result.Compatible && !result.IsAmbiguous)
                result = result with { Error = () => Messaging.CouldNotResolveFunction(writtenName, arguments) };
            var newArguments = result.Arguments
                .Select(cr => cr.Result)
                .ToArray();
            var expression = CreateNode(result.Function, null, result, newArguments);
            // An ambiguous or failed match has no result type to offer: result.Function is only the first
            // candidate, so typing the expression by it would make every later error about the wrong type.
            if (!result.Compatible)
                return Failed(expression, result, arguments);
            if (result.Function is SystemFunction systemFunction)
                expression = systemFunction.Validate(expression);
            var newResultType = ReplaceGenericType(result.Function.ResultTypeSpecifier!, result.GenericInferences);
            return expression
                .WithResultType(newResultType);
        }

        /// <summary>
        /// Invokes a user defined function.
        /// </summary>
        /// <param name="function">The overloaded function to invoke.</param>
        /// <param name="library">The libary in which this function is defined, or <see langword="null"/> if the function is colocated within the same library as the invocation site.</param>
        /// <param name="arguments">The arguments to invoke.</param>
        /// <returns>The invocation of the best-matching overload.</returns>
        internal Expression Invoke(IHasSignature function, string? library, params Expression[] arguments)
        {
            if (function is SystemFunction systemFunction && systemFunction.Invoker is not null)
            {
                // An invoker builds the call from the arguments itself, so the signature's own count cannot be checked
                // here; only a count that no call can have is reported: none at all for a function that takes some, or
                // more than it takes. A function that reads the patient's birth date gets it before the arguments of
                // the call, and the operator it invokes with them reports a wrong count.
                var operandCount = function.Operands.Count();
                if (systemFunction.ReadsPatientBirthDate
                    || (arguments.Length <= operandCount && (arguments.Length > 0 || operandCount == 0)))
                    return systemFunction.Invoker(this, arguments);
                return Failed(ArgumentCountMismatch(function, library, arguments), MatchSignature(function, arguments), arguments);
            }
            var result = MatchSignature(function, arguments);
            var newArguments = result.Arguments
                .Select(cr => cr.Result)
                .ToArray();
            var expression = CreateNode(function, library, result, newArguments);
            if (!result.Compatible)
                return Failed(expression, result, arguments);
            // A system function reached by function syntax gets the same validators as one reached by its operator.
            if (function is SystemFunction sysFn)
                expression = sysFn.Validate(expression);
            var newResultType = ReplaceGenericType(function.ResultTypeSpecifier!, result.GenericInferences);
            return expression
                .WithResultType(newResultType);
        }

        internal Expression Invoke(SignatureMatchResult result, string? library = null)
        {
            var args = result.Arguments.Select(arg => arg.Result).ToArray();
            if (result.Compatible)
            {
                if (result.Function is SystemFunction sysFunc)
                    return Invoke(sysFunc, args);
                else if (library is null)
                    throw new System.ArgumentException($"Library must be non-null when invoking a user defined function.", nameof(library));
                else
                    return Invoke(result.Function, library, args);
            }
            else
                return Failed(CreateNode(result.Function, null, result, args), result, args);
        }

        /// <summary>
        /// Builds the node of a call to <paramref name="function"/>. The node of a system function has a place for each
        /// argument its signature takes, so a call to one with too few or too many arguments gets a
        /// <see cref="FunctionRef"/> holding the arguments instead.
        /// </summary>
        private Expression CreateNode(IHasSignature function, string? library, SignatureMatchResult result, Expression[] arguments)
        {
            if (function is SystemFunction && (result.HasTooFewArguments || result.HasTooManyArguments))
                return ArgumentCountMismatch(function, library, arguments);

            var node = ElmFactory.CreateElmNode(function, library, arguments);
            // The signature names the overload called, so it has the declared type of an argument passed without a cast.
            if (result.Compatible && function is not SystemFunction && node is FunctionRef call)
                call.signature = function.BuildSignatureFromOperands();
            return node;
        }

        /// <summary>
        /// Whether an argument of <paramref name="argumentType"/> is passed to an operand of <paramref name="function"/>
        /// declared <paramref name="operandType"/>, a supertype of it, without a cast, as the reference translator passes
        /// it: a value of any type for <c>Any</c>, or a <c>FHIR.Communication</c> for a <c>FHIR.DomainResource</c>.
        /// </summary>
        /// <remarks>
        /// The cast stays where the ELM-to-C# compiler needs it, because the class of the subtype does not derive from the
        /// class of the supertype. That is so for a type that holds a System value, such as <c>FHIR.integer</c> with its
        /// subtype <c>FHIR.positiveInt</c>, and for <c>BackboneElement</c> with its subtypes <c>Timing</c> and
        /// <c>Dosage</c>. A System type other than <c>Any</c> and a system function keep it too.
        /// </remarks>
        private bool TakesSubtypeWithoutCast(IHasSignature function, TypeSpecifier argumentType, TypeSpecifier operandType)
        {
            if (operandType == SystemTypes.AnyType)
                return isSubtype();
            if (function is SystemFunction || operandType is not NamedTypeSpecifier named)
                return false;
            var (uri, name) = named;
            return uri != SystemTypes.SystemModelUri
                && name != "BackboneElement"
                && isSubtype()
                && Provider.FindTypeInfoByNamedType(named).Type is Model.ClassInfo type
                && !(Provider.TryGetElement(type, "value", out var value) && value?.elementType?.StartsWith("System.") == true);

            bool isSubtype() => CoercionProvider.GetCoercionCost(argumentType, operandType) == CoercionCost.Subtype;
        }

        private static FunctionRef ArgumentCountMismatch(IHasSignature function, string? library, Expression[] arguments) =>
            new() { name = function.Name, libraryName = library, operand = arguments };

        /// <summary>
        /// Completes the node built for a match that is not compatible (no overload applies, the call is ambiguous,
        /// or the argument count is wrong): it reports the match's error and is typed <c>Any</c>, so that
        /// the diagnostics point at this call instead of cascading from a guessed result type.
        /// The node is not validated, since its operands were never coerced to a signature that applies.
        /// </summary>
        private Expression Failed(Expression expression, SignatureMatchResult result, Expression[] arguments)
        {
            // Building the node may already have reported that the call does not resolve, for a precision argument that
            // names no precision; the call gets one error.
            if (expression.annotation?.OfType<CqlToElmError>().Any() != true)
                expression.AddError(result.Error() ?? Messaging.CouldNotResolveFunction(result.Function.Name, arguments));
            return expression.WithResultType(SystemTypes.AnyType);
        }


        #region Generic inference

        private static readonly System.Collections.ObjectModel.ReadOnlyDictionary<string, TypeSpecifier> EmptyInferences = new(new Dictionary<string, TypeSpecifier>());

        internal SignatureMatchResult MatchSignature(IHasSignature candidate, params Expression[] arguments)
        {
            var operands = candidate.Operands.ToArray() ?? Array.Empty<OperandDef>();
            var operandTypes = operands.Select(op => op.operandTypeSpecifier).ToArray();
            var flags = SignatureMatchFlags.None;
            int requiredArgumentCount = operands.Length;
            if (candidate is SystemFunction systemFunction && systemFunction.RequiredParameterCount.HasValue)
                requiredArgumentCount = Math.Min(systemFunction.RequiredParameterCount.Value, requiredArgumentCount);
            if (arguments.Length > operands.Length)
                flags |= SignatureMatchFlags.TooManyArguments;
            else if (arguments.Length < requiredArgumentCount)
                flags |= SignatureMatchFlags.TooFewArguments;
            if (flags > SignatureMatchFlags.None)
            {
                // too many or too few arguments; issue could not resolve error
                var conversionResults = arguments
                    .Select(arg => new CoercionResult<Expression>(arg, CoercionCost.ExactMatch))
                    .ToArray();
                return new SignatureMatchResult(candidate, conversionResults, EmptyInferences, flags, ()=> Messaging.CouldNotResolveFunction(candidate.Name, arguments));
            }
            // doing this to make debugging easier
            CoercionResult<Expression>[]? newOperands = null;
            IDictionary<string, TypeSpecifier>? genericInferences = null;
            IDictionary<string, TypeSpecifier>? anyInference = null;
            var lowestCost = (int)CoercionCost.Incompatible;
            // For each argument, try to use it for inference.
            // As we go, keep track of which of those inferences results in the cheapest translation cost.
            for (int i = 0; i < arguments.Length; i++)
            {
                var argumentType = arguments[i].resultTypeSpecifier;
                var operandType = operands[i].operandTypeSpecifier;
                var inferences = InferGenericArgument(argumentType, operandType);
                if (inferences.Count > 0)
                {
                    if (inferences.All(kvp => kvp.Value == SystemTypes.AnyType))
                        anyInference = inferences;
                    else
                    {
                        var replaced = ReplaceGenericArguments(operandTypes, arguments, inferences);

                        var cost = replaced.Sum(operand => (int)operand.Cost);
                        if (cost < lowestCost && !convertsToBoundChoice(inferences, replaced))
                        {
                            lowestCost = cost;
                            newOperands = replaced;
                            genericInferences = inferences;
                        }
                    }
                }
            }
            // Also try the implicit conversion targets of each argument as potential type inferences, and keep
            // whichever inference is cheapest. This handles cases like Equivalent(FHIR.CodeableConcept, Code), where
            // both can be implicitly converted to Concept but neither can be directly converted to the other, and
            // Count(ValueSet), where expanding the value set to List<Code> is cheaper than promoting it to
            // List<ValueSet>.
            {
                for (int i = 0; i < arguments.Length; i++)
                {
                    var argumentType = arguments[i].resultTypeSpecifier;
                    var operandType = operands[i].operandTypeSpecifier;

                    foreach (var targetType in CoercionProvider.GetImplicitConversionTargets(argumentType))
                        tryInference(targetType, operandType);
                }
            }
            // A choice can be used wherever one of its alternatives is expected, through an implicit cast to that
            // alternative, so when nothing above found a compatible inference that binds an actual type, each
            // alternative and its implicit conversion targets are tried as inferences too. This handles Start(Choice<FHIR.dateTime, FHIR.Period>),
            // where the choice is cast to FHIR.Period and converted to Interval<DateTime>, since a choice is never
            // itself an interval point type. When alternatives bind the parameters differently at the same cost, the
            // binding the others convert to implicitly is taken, as DateTime for Choice<Interval<Date>,
            // Interval<DateTime>>; the choice is still only cast to it, so a value of another alternative is null.
            // Without such a binding the call is ambiguous, as for Start(Choice<FHIR.Range, FHIR.Period>).
            if (newOperands is null)
            {
                var cheapest = new List<(IDictionary<string, TypeSpecifier> Inferences, CoercionResult<Expression>[] Operands)>();
                for (int i = 0; i < arguments.Length; i++)
                {
                    var operandType = operands[i].operandTypeSpecifier;
                    if (arguments[i].resultTypeSpecifier is not ChoiceTypeSpecifier choice || !GenericParameterNames(operandType).Any())
                        continue;
                    var sources = ElmFactory.FlattenChoice(choice)
                        .Distinct()
                        .SelectMany(alternative => CoercionProvider.GetImplicitConversionTargets(alternative).Prepend(alternative));
                    foreach (var source in sources)
                    {
                        var inferences = InferGenericArgument(source, operandType);
                        if (inferences.Count == 0 || inferences.All(kvp => kvp.Value == SystemTypes.AnyType))
                            continue;
                        var replaced = ReplaceGenericArguments(operandTypes, arguments, inferences);
                        var cost = replaced.Sum(operand => (int)operand.Cost);
                        if (cost < lowestCost)
                        {
                            lowestCost = cost;
                            cheapest.Clear();
                        }
                        if (cost == lowestCost && cost < (int)CoercionCost.Incompatible
                            && !cheapest.Any(match => sameBindings(match.Inferences, inferences)))
                            cheapest.Add((inferences, replaced));
                    }
                }
                var widest = cheapest
                    .Where(match => cheapest.All(other => other == match || convertsTo(other.Inferences, match.Inferences)))
                    .ToArray();
                if (widest is [var chosen])
                    (genericInferences, newOperands) = chosen;
                else if (cheapest.Count > 1)
                {
                    var tied = cheapest
                        .Select(match => new SignatureMatchResult(candidate, match.Operands, match.Inferences, SignatureMatchFlags.None, () => null))
                        .ToArray();
                    return new SignatureMatchResult(candidate, cheapest[0].Operands, cheapest[0].Inferences, SignatureMatchFlags.Ambiguous,
                        () => Messaging.CallIsAmbiguous(candidate.Name, arguments, tied));
                }
            }

            if (newOperands != null && genericInferences != null)
            {
                return new SignatureMatchResult(candidate, newOperands, genericInferences, flags, () => null);
            }
            else if (anyInference != null)
            {
                newOperands = ReplaceGenericArguments(operandTypes, arguments, anyInference);
                return new SignatureMatchResult(candidate, newOperands, anyInference, flags, ()=>null);
            }
            else
            {
                newOperands = new CoercionResult<Expression>[arguments.Length];
                for (int i = 0; i < arguments.Length; i++)
                {
                    // An operand declared Any takes a value of any type as it is, so the argument is passed without
                    // a cast to Any, as the reference translator passes it. The same holds for a value of a subtype.
                    newOperands[i] = TakesSubtypeWithoutCast(candidate, arguments[i].resultTypeSpecifier, operandTypes[i])
                        ? new(arguments[i], CoercionCost.Subtype)
                        : CoercionProvider.Coerce(arguments[i], operandTypes[i]);
                }

                // An argument that is Any, or a list or interval of Any, is compatible with a generic operand
                // without binding its parameter (e.g. Interval<Any> demotes to T through Any). Nothing more
                // specific is known about such a parameter, so it is bound to Any, and the arguments are coerced
                // again against the bound operand types so that no unbound parameter reaches the ELM.
                if (newOperands.All(op => op.Cost != CoercionCost.Incompatible)
                    && arguments.Any(arg => MentionsAny(arg.resultTypeSpecifier)))
                {
                    var unbound = operandTypes
                        .Take(arguments.Length)
                        .SelectMany(GenericParameterNames)
                        .Distinct()
                        .ToDictionary(name => name, _ => (TypeSpecifier)SystemTypes.AnyType);
                    if (unbound.Count > 0)
                    {
                        newOperands = ReplaceGenericArguments(operandTypes, arguments, unbound);
                        return new SignatureMatchResult(candidate, newOperands, unbound, flags, () => null);
                    }
                }
                string? error = null;

                return new SignatureMatchResult(candidate, newOperands, EmptyInferences, default, ()=>error);
            }

            static bool sameBindings(IDictionary<string, TypeSpecifier> first, IDictionary<string, TypeSpecifier> second) =>
                first.Count == second.Count
                && first.All(kvp => second.TryGetValue(kvp.Key, out var type) && type == kvp.Value);

            // Whether every type bound in from converts implicitly to the type bound to the same parameter in to.
            bool convertsTo(IDictionary<string, TypeSpecifier> from, IDictionary<string, TypeSpecifier> to) =>
                from.All(kvp => to.TryGetValue(kvp.Key, out var type)
                    && CoercionProvider.GetCoercionCost(kvp.Value, type)
                        is CoercionCost.ExactMatch or CoercionCost.Subtype or CoercionCost.ImplicitToSimpleType or CoercionCost.ImplicitToClassType);

            // Keeps the inference from source when it binds an actual type and converts the arguments at a lower
            // total cost than the cheapest so far.
            void tryInference(TypeSpecifier source, TypeSpecifier operandType)
            {
                var inferences = InferGenericArgument(source, operandType);
                if (inferences.Count == 0 || inferences.All(kvp => kvp.Value == SystemTypes.AnyType))
                    return;
                var replaced = ReplaceGenericArguments(operandTypes, arguments, inferences);
                var cost = replaced.Sum(operand => (int)operand.Cost);
                if (cost < lowestCost && !convertsToBoundChoice(inferences, replaced))
                {
                    lowestCost = cost;
                    newOperands = replaced;
                    genericInferences = inferences;
                }
            }

            // Whether the inference binds a parameter to a choice that another argument is converted to. A value
            // converts to a choice operand through one of its alternatives, but a parameter is not bound to a choice
            // for that: = between a Choice<Quantity, DateTime> and a Date compares DateTimes and does not convert the
            // Date to the choice. Arguments of operands that do not mention such a parameter do not count.
            bool convertsToBoundChoice(IDictionary<string, TypeSpecifier> inferences, CoercionResult<Expression>[] replaced) =>
                replaced.Index().Any(operand =>
                    operand.Item.Cost is CoercionCost.ImplicitToSimpleType or CoercionCost.ImplicitToClassType
                    && GenericParameterNames(operandTypes[operand.Index])
                        .Any(name => inferences.TryGetValue(name, out var type) && type is ChoiceTypeSpecifier));
        }

        /// <summary>
        /// Whether <paramref name="type"/> is <c>Any</c>, or a list or interval of it, at any depth.
        /// </summary>
        private static bool MentionsAny(TypeSpecifier? type) => type switch
        {
            ListTypeSpecifier list => MentionsAny(list.elementType),
            IntervalTypeSpecifier interval => MentionsAny(interval.pointType),
            _ => type == SystemTypes.AnyType,
        };

        /// <summary>
        /// The names of the generic parameters that occur in <paramref name="type"/>.
        /// </summary>
        private static IEnumerable<string> GenericParameterNames(TypeSpecifier type) => type switch
        {
            ParameterTypeSpecifier generic => [generic.parameterName],
            ListTypeSpecifier list => GenericParameterNames(list.elementType),
            IntervalTypeSpecifier interval => GenericParameterNames(interval.pointType),
            _ => [],
        };

        // At present we are not going to consider generics with mulitple type arguments, as those do not exist in any system functions.
        // We'll leave the type as Dictionary for now for future proofing
        internal Dictionary<string, TypeSpecifier> InferGenericArgument(TypeSpecifier argumentType, TypeSpecifier operandType)
        {
            if (operandType is ParameterTypeSpecifier genericOperand)
            {
                if (argumentType is not ListTypeSpecifier && argumentType is not IntervalTypeSpecifier)
                    return new() { { genericOperand.parameterName, argumentType } };
            }
            else if (operandType is ListTypeSpecifier listOperand)
            {
                if (argumentType is ListTypeSpecifier listArgument)
                    return InferNestedGeneric(listArgument.elementType, listOperand.elementType);
                else
                    return InferGenericArgument(argumentType, listOperand.elementType);
            }
            else if (operandType is IntervalTypeSpecifier intervalOperand)
            {
                if (argumentType is IntervalTypeSpecifier intervalArgument)
                    return InferNestedGeneric(intervalArgument.pointType, intervalOperand.pointType);
                else if (CoercionProvider.HasConversionToIntervalThroughModel(argumentType, out var pointType))
                    return InferGenericArgument(pointType, intervalOperand.pointType);
                else
                    return InferGenericArgument(argumentType, intervalOperand.pointType);
            }
            return new();

            Dictionary<string, TypeSpecifier> InferNestedGeneric(TypeSpecifier argumentType, TypeSpecifier operandType) =>
                (operandType, argumentType) switch
                {
                    (ParameterTypeSpecifier generic, _) => new() { { generic.parameterName, argumentType } },
                    (ListTypeSpecifier opList, ListTypeSpecifier argList) => InferNestedGeneric(argList.elementType, opList.elementType),
                    (ListTypeSpecifier opList, _) => InferNestedGeneric(argumentType, opList.elementType),
                    (IntervalTypeSpecifier opInt, IntervalTypeSpecifier argInt) => InferNestedGeneric(argInt.pointType, opInt.pointType),
                    (IntervalTypeSpecifier opInt, _) => InferNestedGeneric(argumentType, opInt.pointType),
                    _ => new()
                };
        }

        internal CoercionResult<Expression>[] ReplaceGenericArguments(TypeSpecifier[] operandTypes,
            Expression[] arguments, IDictionary<string, TypeSpecifier> replacements)
        {
            var convertedArguments = new CoercionResult<Expression>[arguments.Length];
            for (int i = 0; i < arguments.Length; i++)
            {
                var argument = arguments[i];
                var operandType = operandTypes[i];
                convertedArguments[i] = ReplaceGenericArgument(operandType, argument, replacements);
            }
            return convertedArguments;
        }

        internal static TypeSpecifier ReplaceGenericType(TypeSpecifier type, IDictionary<string, TypeSpecifier> replacements)
        {
            if (type is ParameterTypeSpecifier generic)
            {
                if (replacements.TryGetValue(generic.parameterName, out var resolvedType))
                    return resolvedType;
                else throw new ArgumentException($"Generic type {generic.parameterName} does not have a replacement defined.", nameof(replacements));
            }
            else if (type is ListTypeSpecifier listType)
                return ReplaceGenericType(listType.elementType, replacements).ToListType();
            else if (type is IntervalTypeSpecifier intervalType)
                return ReplaceGenericType(intervalType.pointType, replacements).ToIntervalType();
            else return type;
        }

        internal CoercionResult<Expression> ReplaceGenericArgument(TypeSpecifier operandType, Expression argument, IDictionary<string, TypeSpecifier> replacements)
        {
            var newType = ReplaceGenericType(operandType, replacements);
            var conversion = CoercionProvider.Coerce(argument, newType);
            return conversion;
        }

        /// <summary>
        /// Picks the function which has the lowest total cost in converting its operands to be compatible with the invocation.
        /// </summary>
        internal SignatureMatchResult MatchSignature(OverloadedFunctionDef overloadedFunction, params Expression[] arguments)
        {
            var matches = overloadedFunction.Functions
                .Select(function => MatchSignature(function, arguments));
            var compatible = matches
                .Where(result => result.Compatible)
                .ToArray();
            // A generic match that binds all its generic parameters to Any only because some arguments are the null
            // literal ranks after another generic match that binds them to an actual type, as in the reference
            // translator: Coalesce({1}, null, {2}) is a List<Integer>, not an Any. An argument that is typed Any but
            // may hold a value keeps the Any binding in the running, so Coalesce(1 as Any, {2}) stays an Any.
            // Non-generic matches are left to the cost ranking below. See #1982 for aligning inference itself with
            // the reference translator.
            if (compatible.Any(bindsActualType) && arguments.All(argument => argument.resultTypeSpecifier != SystemTypes.AnyType || argument is Null))
                compatible = compatible.Where(result => !infersAny(result)).ToArray();
            SignatureMatchResult? candidate;
            if (match(compatible, out candidate))
                return candidate;
            // else, issue could not resolve.
            var firstMatch = matches.First();
            var result = new SignatureMatchResult(firstMatch.Function,
                firstMatch.Arguments,
                firstMatch.GenericInferences,
                firstMatch.Flags,
                ()=>Messaging.CouldNotResolveFunction(firstMatch.Function.Name, arguments));
            return result;

            // Whether every generic parameter of the match is bound to Any.
            bool infersAny(SignatureMatchResult result) =>
                result.GenericInferences.Count > 0
                && result.GenericInferences.All(kvp => kvp.Value == SystemTypes.AnyType);

            // Whether the match is generic and binds at least one of its parameters to something other than Any.
            bool bindsActualType(SignatureMatchResult result) =>
                result.GenericInferences.Count > 0 && !infersAny(result);

            bool match(SignatureMatchResult[] matches, [NotNullWhen(true)] out SignatureMatchResult? result)
            {
                var byCost = matches
                   .GroupBy(result => result.TotalCost)
                   .OrderBy(group => group.Key)
                   .ToArray();
                if (byCost.Length > 0)
                {
                    var cheapest = byCost[0].ToArray();
                    // A library's own function takes precedence over a System one it ties with, as
                    // SymbolTable.TryResolveFunction lets it replace a System overload of the same signature.
                    if (cheapest.Length > 1 && cheapest.Where(m => m.Function is not SystemFunction).ToArray() is [var libraryFunction])
                        cheapest = [libraryFunction];
                    // Among the rest, the overload whose operand types rank first takes precedence, as in the
                    // reference translator: Before(DateTime, DateTime) over Before(Interval<DateTime>, DateTime) for
                    // a choice of DateTime and Interval<DateTime>. Not when an argument is typed Any, such as an
                    // untyped null, which ties the List and Interval overloads of contains and in (#2039).
                    if (cheapest.Length > 1 && !arguments.Any(argument => argument.resultTypeSpecifier == SystemTypes.AnyType))
                        cheapest = cheapest.GroupBy(typePrecedence).MinBy(group => group.Key)!.ToArray();
                    if (cheapest.Length == 1)
                    {
                        result = cheapest[0];
                        return true;
                    }
                    else if (cheapest.Length > 0)
                    {
                        result = new(cheapest[0].Function,
                            cheapest[0].Arguments,
                            cheapest[0].GenericInferences,
                            cheapest[0].Flags | SignatureMatchFlags.Ambiguous,
                            ()=> Messaging.CallIsAmbiguous(overloadedFunction.Name, arguments, cheapest));
                        return true;
                    }
                }
                result = null;
                return false;
            }

            // The rank of a match by its operand types, lowest first, as the reference translator ranks overloads that
            // tie on the cost of the conversions: a simple type, a tuple, a class, an interval, a list, then a choice.
            int typePrecedence(SignatureMatchResult match) =>
                match.Function.Operands.Take(match.Arguments.Length).Sum(operand =>
                    ReplaceGenericType(operand.operandTypeSpecifier, match.GenericInferences) switch
                {
                    NamedTypeSpecifier named when CoercionProvider.IsSimpleType(named) => 1,
                    TupleTypeSpecifier => 2,
                    NamedTypeSpecifier named when CoercionProvider.IsClassType(named) => 3,
                    IntervalTypeSpecifier => 4,
                    ListTypeSpecifier => 5,
                    ChoiceTypeSpecifier => 6,
                    _ => 7,
                });
        }


        #endregion
    }


}
