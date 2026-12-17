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
    /// Gives the calls of a model's conversion functions (such as <c>FHIRHelpers.ToString</c>) the signature of the overload
    /// they call. <see cref="CoercionProvider"/> creates these calls without knowing which libraries are included, so
    /// the overload is resolved afterwards, in the scope of the library being built, and a call to a library that is
    /// not included is reported there.
    /// </summary>
    internal static class ConversionSignatures
    {
        /// <summary>
        /// The conversion calls created by <see cref="CoercionProvider"/>. A call is only marked, so it is forgotten
        /// together with the ELM it is part of.
        /// </summary>
        private static readonly ConditionalWeakTable<FunctionRef, object> Conversions = new();

        /// <summary>
        /// Marks <paramref name="call"/> as the call of a model's conversion function, whose signature <see cref="Fill"/> sets.
        /// </summary>
        public static FunctionRef MarkAsConversion(FunctionRef call)
        {
            Conversions.AddOrUpdate(call, Conversions);
            return call;
        }

        /// <summary>
        /// Sets the signature of every conversion call in <paramref name="root"/> that resolves to exactly one overload
        /// in the library it names. A call whose overload cannot be determined keeps no signature. A call to a library
        /// that is not included is an error, positioned at the expression it converts, and no longer names the library,
        /// so that the ELM references no library it has no include for. An expression converted to several types, such
        /// as each alternative of a choice, is reported once per library.
        /// </summary>
        public static void Fill(Element root, ISymbolScope scope, CoercionProvider coercionProvider, MessageProvider messaging)
        {
            // The libraries not included, by the position of the expression converted, already reported.
            var reported = new HashSet<(string Library, string? Locator)>();
            var walker = new ElmTreeWalker(node =>
            {
                if (node is not FunctionRef { libraryName: { } libraryName } call || !Conversions.TryGetValue(call, out _))
                    return false;

                if (!scope.TryGetLibraryNameFromLocalAlias(libraryName, out _))
                {
                    var converted = call.operand is [var operand] ? operand : null;
                    call.libraryName = null;
                    if (reported.Add((libraryName, converted?.locator)))
                    {
                        var error = new CqlToElmError
                        {
                            message = messaging.ConversionLibraryNotIncluded(converted?.resultTypeSpecifier, call.resultTypeSpecifier, libraryName, call.name),
                            errorSeverity = ErrorSeverity.error,
                            errorSeveritySpecified = true,
                            errorType = ErrorType.semantic,
                        };
                        error.TrySetPosition(converted?.locator);
                        call.AddError(error);
                    }
                }
                else if (call is { signature: null, operand: [{ resultTypeSpecifier: { } argumentType }] }
                    && scope.TryResolveSymbol(libraryName, call.name, out var definition)
                    && MostSpecificOverload(definition, argumentType, coercionProvider) is { } overload)
                {
                    call.signature = [overload];
                }

                return false;
            });
            walker.Start(root);
        }

        /// <summary>
        /// Returns the operand type of the single-operand overload of <paramref name="definition"/> that takes
        /// <paramref name="argumentType"/> or the closest of its base types, or <see langword="null"/> if there is no
        /// such overload or no single closest one.
        /// </summary>
        private static TypeSpecifier? MostSpecificOverload(IDefinitionElement? definition, TypeSpecifier argumentType, CoercionProvider coercionProvider)
        {
            IEnumerable<IHasSignature> functions = definition switch
            {
                OverloadedFunctionDef overloaded => overloaded.Functions,
                IHasSignature function => [function],
                _ => [],
            };

            // A library calling another sees only its public functions.
            var applicable = functions
                .Where(function => function.Access == AccessModifier.Public)
                .Select(function => function.Operands.ToArray())
                .Where(operands => operands.Length == 1 && operands[0].operandTypeSpecifier is not null)
                .Select(operands => operands[0].operandTypeSpecifier)
                .Where(operandType => IsSameOrSubtype(argumentType, operandType))
                .ToArray();

            var mostSpecific = applicable
                .Where(candidate => applicable.All(other => IsSameOrSubtype(candidate, other)))
                .ToArray();

            return mostSpecific.Length == 1 ? mostSpecific[0] : null;

            bool IsSameOrSubtype(TypeSpecifier type, TypeSpecifier of) =>
                coercionProvider.GetCoercionCost(type, of) is CoercionCost.ExactMatch or CoercionCost.Subtype;
        }
    }
}
