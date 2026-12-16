/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{
    /// <summary>
    /// Gives the calls of a model's conversion functions (such as <c>FHIRHelpers.ToString</c>) the signature of the overload
    /// they call. <see cref="CoercionProvider"/> creates these calls without knowing which libraries are included, so
    /// the overload is resolved afterwards, in the scope of the library being built.
    /// </summary>
    internal static class ConversionSignatures
    {
        /// <summary>
        /// Sets the signature of every conversion call in <paramref name="root"/> that resolves to exactly one overload
        /// in the library it names. A call whose overload cannot be determined keeps no signature.
        /// </summary>
        public static void Fill(Element root, ISymbolScope scope, CoercionProvider coercionProvider)
        {
            var walker = new ElmTreeWalker(node =>
            {
                // A call written in CQL always has a signature, if only an empty one: one without is a conversion.
                if (node is FunctionRef { signature: null, libraryName: { } libraryName, operand: [{ resultTypeSpecifier: { } argumentType }] } call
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

            var applicable = functions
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
