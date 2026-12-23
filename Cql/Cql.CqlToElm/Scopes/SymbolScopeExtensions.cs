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

        public static Expression Ref(this ISymbolScope symbolScope, MessageProvider messaging, string? libraryAlias, string identifier)
        {
            // A function can only be called: as the reference translator does, its name alone does not resolve.
            var success = TryResolveSymbol(symbolScope, libraryAlias, identifier, out var result) && result is not IFunctionElement;
            if (success)
            {
                try
                {
                    var reference = result!.ToRef(libraryAlias);
                    // A private definition can only be referenced from the library that defines it.
                    if (libraryAlias is not null && result.Access == AccessModifier.Private)
                        reference.AddError(messaging.IdentifierIsPrivate(identifier, libraryAlias));
                    return reference;
                }
                catch (InvalidOperationException io) 
                {
                    if (io.Message == "ValueFactory attempted to access the Value property of this instance.")
                        return MakeErrorReference(libraryAlias, identifier, messaging.CannotResolveCircularReference(identifier));
                    else throw;
                }
            }
            else
            {
                if (libraryAlias is not null)
                {
                    if (symbolScope.TryGetLibraryNameFromLocalAlias(libraryAlias, out var libraryName))
                        return MakeErrorReference(libraryAlias, identifier, messaging.CouldNotResolveInLibrary(identifier, libraryName!));
                    else
                        return MakeErrorReference(libraryAlias, identifier, messaging.CouldNotResolveInLibrary(identifier, libraryAlias));
                }
                else
                {
                    return MakeErrorReference(libraryAlias, identifier, messaging.CouldNotResolveInCurrent(identifier));
                }
            }
        }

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
