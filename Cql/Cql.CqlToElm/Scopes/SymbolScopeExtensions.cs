/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm
{
    internal static class SymbolScopeExtensions
    {
        public static IdentifierRef MakeErrorReference(string? libraryName, string identifier, string error) =>
             new IdentifierRef() { libraryName = libraryName, name = identifier }
                .WithResultType(SystemTypes.AnyType)
                .AddError(error);

        /// <summary>
        /// The reference to the definition named <paramref name="identifier"/> in the current scope of <paramref name="libraryBuilder"/>,
        /// or in the library included as <paramref name="libraryAlias"/>. A reference that closes a cycle of definitions, or
        /// that is to a definition in a cycle, has an error, as has one that does not resolve.
        /// </summary>
        public static Expression Ref(this LibraryBuilder libraryBuilder, MessageProvider messaging, string? libraryAlias, string identifier)
        {
            var symbolScope = libraryBuilder.CurrentScope;
            // A function can only be called: as the reference translator does, its name alone does not resolve.
            var success = TryResolveSymbol(symbolScope, libraryAlias, identifier, out var result) && result is not IFunctionElement;
            if (success)
            {
                if (libraryBuilder.Cycles.IsBeingBuilt(result!, out _))
                {
                    libraryBuilder.Cycles.AddReference(result!);
                    return MakeErrorReference(libraryAlias, identifier, messaging.CannotResolveCircularReference(identifier));
                }

                var reference = result!.ToRef(libraryAlias);
                // A private definition can only be referenced from the library that defines it.
                if (libraryAlias is not null && result.Access == AccessModifier.Private)
                    reference.AddError(messaging.IdentifierIsPrivate(identifier, symbolScope.GetLibraryName(libraryAlias)));
                else if (libraryBuilder.Cycles.AddReference(result))
                    reference.AddError(messaging.CannotResolveCircularReference(identifier));
                return reference;
            }
            else
            {
                if (libraryAlias is not null)
                {
                    return MakeErrorReference(libraryAlias, identifier, messaging.CouldNotResolveInLibrary(identifier, symbolScope.GetLibraryName(libraryAlias)));
                }
                else
                {
                    return MakeErrorReference(libraryAlias, identifier, messaging.CouldNotResolveInCurrent(identifier));
                }
            }
        }

        /// <summary>
        /// The overloads of <paramref name="functions"/>: a function that is not overloaded is its own only overload, and
        /// <see langword="null"/> has none.
        /// </summary>
        public static IReadOnlyList<IHasSignature> Overloads(this IFunctionElement? functions) => functions switch
        {
            OverloadedFunctionDef overloaded => overloaded.Functions,
            IHasSignature function => [function],
            _ => [],
        };

        public static bool TryGetLibraryNameFromLocalAlias(this ISymbolScope symbolScope, string libraryAlias, out string? libraryName)
        {
            if (symbolScope.TryResolveSymbol(null, libraryAlias, out var ele) && ele is ReferencedLibrary ids)
            {
                libraryName = ids!.path;
                return true;
            }
            libraryName = null;
            return false;
        }

        /// <summary>
        /// The name of the library included as <paramref name="libraryAlias"/>, by which messages name it, or the alias
        /// itself where it names no included library.
        /// </summary>
        public static string GetLibraryName(this ISymbolScope symbolScope, string libraryAlias) =>
            symbolScope.TryGetLibraryNameFromLocalAlias(libraryAlias, out var libraryName) ? libraryName! : libraryAlias;

        /// <summary>
        /// Try to resolve the given identifier.
        /// </summary>
        /// <returns>True if the identifier was found, false otherwise. <paramref name="result"/> will contain the reference
        /// to the definition in the <see cref="ISymbolScope"/> on success or an <see cref="IdentifierRef"/> with an error 
        /// annotation otherwise.</returns>
        public static bool TryResolveSymbol(this ISymbolScope symbolScope, string? libraryName, string identifier, out IDefinitionElement? result)
        {
            result = null;
            if (libraryName is null)
            {
                return symbolScope.TryResolveSymbol(identifier, out result);
            }
            else
            {
                if (symbolScope.TryResolveSymbol(libraryName, out var library))
                {
                    if (library is ReferencedLibrary referencedLibrary)
                    {
                        return referencedLibrary.Symbols.TryResolveSymbol(identifier, out result);
                    }
                }
            }
            result = null;
            return false;
        }

    }
}
