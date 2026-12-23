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
    /// built, where all functions of a library are known. The cast stays where the ELM-to-C# compiler needs it:</para>
    /// <list type="bullet">
    /// <item>The class of the subtype does not derive from the class of the supertype. That is so for a type that holds a
    /// System value, such as <c>FHIR.integer</c> with its subtype <c>FHIR.positiveInt</c>, and for some subtypes of
    /// <c>BackboneElement</c>, such as <c>Timing</c> and <c>Dosage</c>: an operand of that type keeps the cast for all.</item>
    /// <item>Another function of the same C# name could take the value. The C# call has no signature, so C# chooses
    /// the overload by the classes of the arguments, and one class can hold several types of a model.</item>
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
                            && !AnotherOverloadCouldApply(call, scope, modelProvider))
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
                && !HoldsSystemValue(classInfo, modelProvider);
        }

        private static bool HoldsSystemValue(Model.ClassInfo classInfo, IModelProvider modelProvider) =>
            modelProvider.TryGetElement(classInfo, "value", out var value)
            && value!.TryGetTypeSpecifierForElement(modelProvider, out var valueType, out _)
            && valueType is NamedTypeSpecifier named
            && IsSystemType(named);

        /// <summary>
        /// Whether the library that defines the function <paramref name="call"/> names has another function that C# could
        /// choose for the arguments: one of the same C# name with as many operands, each of the same kind as in the signature
        /// of the call.
        /// </summary>
        private static bool AnotherOverloadCouldApply(FunctionRef call, ISymbolScope scope, IModelProvider modelProvider)
        {
            var library = scope;
            if (call.libraryName is not null)
            {
                if (!scope.TryResolveSymbol(call.libraryName, out var symbol) || symbol is not ReferencedLibrary referenced)
                    return true;
                library = referenced.Symbols;
            }
            var name = lettersAndDigits(call.name);
            return library
                .SelectMany(definition => definition switch
                {
                    OverloadedFunctionDef overloaded => overloaded.Functions,
                    IHasSignature function => [function],
                    _ => (IReadOnlyList<IHasSignature>)[],
                })
                .Where(function => lettersAndDigits(function.Name) == name)
                .Select(function => function.Operands.Select(operand => operand.operandTypeSpecifier).ToArray())
                .Any(operandTypes => operandTypes.Length == call.signature.Length
                                     && !operandTypes.SequenceEqual(call.signature)
                                     && operandTypes.Zip(call.signature).All(pair => couldBeSameKind(pair.First, pair.Second)));

            // C# names that are equal come from CQL names that are equal in this form: the C# name of a function has an
            // underscore, or nothing, for a character an identifier cannot have, and "and" for an ampersand.
            static string lettersAndDigits(string name) =>
                string.Concat(name.Replace("&", "and").Where(char.IsLetterOrDigit));

            // Whether one C# argument could be passed for either type. The classes of some model types that hold a System
            // value, such as canonical, convert implicitly from and to the C# type of that value.
            bool couldBeSameKind(TypeSpecifier? left, TypeSpecifier? right)
            {
                if (holdsAnyKind(left) || holdsAnyKind(right))
                    return true;
                if (left is NamedTypeSpecifier l && right is NamedTypeSpecifier r)
                    return (IsSystemType(l), IsSystemType(r)) switch
                    {
                        (true, true) => true,
                        // A type that derives from neither, such as QICore.NotDoneRecorded, can have the class of a System type.
                        (true, false) => rootOf(r) is null || holdsSystemValue(r),
                        (false, true) => rootOf(l) is null || holdsSystemValue(l),
                        // The class of a resource never derives from that of an element, nor the other way around.
                        _ => rootOf(l) is not { } leftRoot || rootOf(r) is not { } rightRoot || leftRoot == rightRoot,
                    };
                return left!.GetType() == right!.GetType();
            }

            static bool holdsAnyKind(TypeSpecifier? type) =>
                type is null or ChoiceTypeSpecifier || type == SystemTypes.AnyType;

            // Resource or Element, whichever the type derives from in its model, or null when that cannot be told.
            string? rootOf(NamedTypeSpecifier type)
            {
                var (uri, typeName) = type;
                return modelProvider.TryFindTypeInfoByName(uri, typeName, out var typeInfo, out _)
                    ? modelProvider.GetBaseTypes(typeInfo!)
                        .Select(baseType => baseType.Name()?.Split('.')[^1])
                        .LastOrDefault(name => name is "Resource" or "Element")
                    : null;
            }

            bool holdsSystemValue(NamedTypeSpecifier type)
            {
                var (uri, typeName) = type;
                return !modelProvider.TryFindTypeInfoByName(uri, typeName, out var typeInfo, out _)
                    || (typeInfo is Model.ClassInfo classInfo && HoldsSystemValue(classInfo, modelProvider));
            }
        }

        private static bool IsSystemType(NamedTypeSpecifier type)
        {
            var (uri, _) = type;
            return uri == SystemTypes.SystemModelUri;
        }
    }
}
