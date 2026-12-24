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
    internal interface ISymbolScope: IEnumerable<IDefinitionElement>, IDisposable
    {
        string Name { get; }

        /// <summary>
        /// The enclosing scope, if any.
        /// </summary>
        ISymbolScope? Parent { get; }

        /// <summary>
        /// Adds a symbol to the scope.
        /// </summary>
        /// <returns>true if the symbol was added, false if it already existed in the symbol table.</returns>
        bool TryAdd(IDefinitionElement symbol);

        /// <summary>
        /// Looks in the scope and its parent scopes and returns all symbols that match the identifier and access modifier.
        /// </summary>
        /// <returns>A list of symbols found, including the (nested) scope it was found in.</returns>
        bool TryResolveSymbol(string identifier, [NotNullWhen(true)] out IDefinitionElement? symbol);

        /// <summary>
        /// The functions of this name that the System library defines, at the root of the parent scopes. The functions of
        /// a library do not hide them here: the caller decides which come first.
        /// </summary>
        bool TryResolveSystemFunction(string identifier, [NotNullWhen(true)] out IFunctionElement? symbol);

        /// <summary>
        /// Gets any referenced libraries in this scope, including those in <see cref="Parent"/> if defined.
        /// </summary>
        IEnumerable<ReferencedLibrary> ReferencedLibraries { get; }

        /// <summary>
        /// Creates a child scope for which this scope is its <see cref="Parent"/>.
        /// </summary>
        /// <returns>A new scope whose <see cref="Parent"/> is this scope.</returns>
        ISymbolScope EnterScope(string name);
    }
}
