/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Runtime.CompilerServices;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// Passes a value of a subtype to a function without the cast to the declared type of the operand, as the reference
    /// translator does: a <c>FHIR.Communication</c> for a <c>FHIR.DomainResource</c>, for example. The signature of the
    /// call names the declared type.
    /// </summary>
    /// <remarks>
    /// <para><see cref="InvocationBuilder"/> writes the cast, and it is taken off afterwards, in the scope of the library being
    /// built, where all functions of the name are known. The cast stays where the ELM-to-C# compiler needs it:</para>
    /// <list type="bullet">
    /// <item>The class of the subtype does not derive from the class of the supertype. That is so for a type that holds a
    /// System value, such as <c>FHIR.integer</c> with its subtype <c>FHIR.positiveInt</c>, and for <c>BackboneElement</c>
    /// with subtypes such as <c>Timing</c> and <c>Dosage</c>.</item>
    /// <item>Another overload could take the value. The C# call has no signature, so C# chooses the overload by the
    /// classes of the arguments, and one class can hold several types of a model.</item>
    /// </list>
    /// </remarks>
    internal static class SubtypeArguments
    {
        /// <summary>
        /// The casts <see cref="InvocationBuilder"/> wrote around an argument, as opposed to those the author wrote. A cast is
        /// only marked, so it is forgotten together with the ELM it is part of.
        /// </summary>
        private static readonly ConditionalWeakTable<As, object> Casts = new();

        /// <summary>
        /// Marks the operands of <paramref name="call"/> that are a cast around one of the <paramref name="arguments"/> it
        /// was invoked with.
        /// </summary>
        public static void MarkCasts(FunctionRef call, Expression[] arguments)
        {
            foreach (var (operand, argument) in call.operand.Zip(arguments))
            {
                if (operand is As cast && ReferenceEquals(cast.operand, argument))
                    Casts.AddOrUpdate(cast, Casts);
            }
        }

        /// <summary>
        /// Takes the marked casts to a supertype off the function calls in <paramref name="root"/>, where the call does not
        /// need them.
        /// </summary>
        public static void RemoveCasts(Element root, ISymbolScope scope, CoercionProvider coercionProvider, IModelProvider modelProvider)
        {
            var walker = new ElmTreeWalker(node =>
            {
                if (node is FunctionRef { operand: { } operands, signature: { } signature } call)
                {
                    for (int i = 0; i < operands.Length; i++)
                    {
                        if (operands[i] is As { operand: { } argument } cast
                            && Casts.TryGetValue(cast, out _)
                            && coercionProvider.GetCoercionCost(argument.resultTypeSpecifier, signature[i]) == CoercionCost.Subtype
                            && ClassesDeriveFrom(signature[i], modelProvider)
                            && !AnotherOverloadCouldApply(call, scope))
                            operands[i] = argument;
                    }
                }
                return false;
            });
            walker.Start(root);
        }

        /// <summary>
        /// Whether the classes of the subtypes of <paramref name="type"/> derive from its own class.
        /// </summary>
        private static bool ClassesDeriveFrom(TypeSpecifier type, IModelProvider modelProvider)
        {
            if (type is not NamedTypeSpecifier named || IsSystemType(named))
                return false;
            var (_, name) = named;
            return name != "BackboneElement"
                && modelProvider.FindTypeInfoByNamedType(named).Type is Model.ClassInfo classInfo
                && !(modelProvider.TryGetElement(classInfo, "value", out var value)
                     && value!.TryGetTypeSpecifierForElement(modelProvider, out var valueType, out _)
                     && valueType is NamedTypeSpecifier namedValueType
                     && IsSystemType(namedValueType));
        }

        /// <summary>
        /// Whether the library that defines the function <paramref name="call"/> names has another function of that name that
        /// C# could choose for the arguments: one with as many operands, each of the same kind as in the signature of the call.
        /// </summary>
        private static bool AnotherOverloadCouldApply(FunctionRef call, ISymbolScope scope)
        {
            if (!scope.TryResolveSymbol(call.libraryName, call.name, out var definition))
                return true;
            IEnumerable<IHasSignature> functions = definition switch
            {
                OverloadedFunctionDef overloaded => overloaded.Functions,
                IHasSignature function => [function],
                _ => [],
            };
            return functions
                .Select(function => function.Operands.Select(operand => operand.operandTypeSpecifier).ToArray())
                .Any(operandTypes => operandTypes.Length == call.signature.Length
                                     && !operandTypes.SequenceEqual(call.signature)
                                     && operandTypes.Zip(call.signature).All(pair => couldBeSameKind(pair.First, pair.Second)));

            static bool couldBeSameKind(TypeSpecifier? left, TypeSpecifier? right) =>
                kindOf(left) is not { } leftKind || kindOf(right) is not { } rightKind || leftKind == rightKind;

            // The kinds of type that no C# conversion leads between, or null for a type that can hold a value of any kind.
            static string? kindOf(TypeSpecifier? type) => type switch
            {
                NamedTypeSpecifier named when named == SystemTypes.AnyType => null,
                NamedTypeSpecifier named => IsSystemType(named) ? "System type" : "model type",
                ListTypeSpecifier => "list",
                IntervalTypeSpecifier => "interval",
                TupleTypeSpecifier => "tuple",
                _ => null,
            };
        }

        private static bool IsSystemType(NamedTypeSpecifier type)
        {
            var (uri, _) = type;
            return uri == SystemTypes.SystemModelUri;
        }
    }
}
