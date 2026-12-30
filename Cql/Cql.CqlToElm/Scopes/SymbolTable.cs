/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.CqlToElm.Builtin;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Scopes
{
    internal class SymbolTable : ISymbolScope
    {
        public SymbolTable(string name, ISymbolScope? parent)
        {
            Name = name;
            Parent = parent;
        }
        private Dictionary<string, IDefinitionElement> LocalSymbols { get; } = new();

        /// <summary>
        /// The libraries included in this scope, in the order they are included, which is the order a fluent call searches them.
        /// </summary>
        private List<ReferencedLibrary> LocalReferencedLibraries { get; } = new();

        public string Name { get; }

        /// <summary>
        /// The enclosing scope, if any.
        /// </summary>
        public ISymbolScope? Parent { get; }

        public ISymbolScope EnterScope(string name) {
            //System.Diagnostics.Debug.WriteLine($"Entering scope {name}");
            return new SymbolTable(name, this);
        }
        public void Dispose() { } // do nothing


        public bool TryAdd(IDefinitionElement symbol)
        {
            if (symbol is IFunctionElement function)
            {
                if (LocalSymbols.TryGetValue(symbol.Name, out var existing))
                {
                    if (existing is IFunctionElement existingFunction)
                    {
                        // A function with the same operand types is a redefinition, not an overload.
                        if (!OverloadedFunctionDef.CanCombine(existingFunction, function))
                            return false;

                        // replace existing symbol with new overload.
                        LocalSymbols[symbol.Name] = OverloadedFunctionDef.Create(existingFunction, function);
                        return true;
                    }
                    else
                        return false;
                }
                else
                    symbol = OverloadedFunctionDef.Create(function);
            }
            if (!LocalSymbols.TryAdd(symbol.Name, symbol))
                return false;

            if (symbol is ReferencedLibrary referencedLibrary)
                LocalReferencedLibraries.Add(referencedLibrary);
            return true;
        }


        public bool TryResolveSymbol(string identifier, [NotNullWhen(true)] out IDefinitionElement? symbol)
        {
            if (LocalSymbols.TryGetValue(identifier, out symbol))
                return true;
            else if (Parent is not null && Parent.TryResolveSymbol(identifier, out symbol))
                return true;
            symbol = null;
            return false;
        }

        /// <summary>
        /// The functions of this name that the System library defines, at the root of the parent scopes. The functions of
        /// a library do not hide them here: the caller decides which come first.
        /// </summary>
        public bool TryResolveSystemFunction(string identifier, [NotNullWhen(true)] out IFunctionElement? symbol)
        {
            symbol = null;
            return Parent switch
            {
                SystemLibrary system => system.TryResolveSystemFunction(identifier, out symbol),
                SymbolTable table => table.TryResolveSystemFunction(identifier, out symbol),
                _ => false,
            };
        }

        /// <summary>
        /// The functions of this name defined in this scope itself, without those its parent scopes define.
        /// </summary>
        public bool TryResolveLocalFunction(string identifier, [NotNullWhen(true)] out IFunctionElement? symbol)
        {
            symbol = LocalSymbols.TryGetValue(identifier, out var local) ? local as IFunctionElement : null;
            return symbol is not null;
        }

        /// <summary>
        /// The functions of this name that a call in method syntax searches, for the symbol table of a library.
        /// </summary>
        /// <returns>
        /// The candidates in the order the call searches them: the functions of this library and then the System functions,
        /// with <see langword="null"/> as library name, then the functions of each referenced library, under its local
        /// identifier, in the order the libraries are included. The call goes to the first candidate with an applicable
        /// overload, even when a later one matches the arguments better.
        /// </returns>
        public IEnumerable<(string? LibraryName, IFunctionElement Functions)> ResolveFluentFunctionCandidates(string identifier)
        {
            if (TryResolveLocalFunction(identifier, out var local))
                yield return (null, local);

            if (TryResolveSystemFunction(identifier, out var system))
                yield return (null, system);

            foreach (var refLib in ReferencedLibraries)
            {
                // We don't call ResolveFluentFunctionCandidates because fluent functions are not resolved two libraries apart.
                // In other words,if lib A includes lib B and lib B includes C,
                // then A cannot resolve fluents in lib C.
                // If we used ResolveFluentFunctionCandidates here, we'd get that behavior.
                // So, don't.
                // system functions will be in reference scope through their parent symbol table
                // don't include those, as they're already in scope through this library's locals.
                if (refLib.TryResolveOwnFunction(identifier, out var rf))
                    yield return (refLib.localIdentifier, rf);
            }
        }

        public IEnumerable<ReferencedLibrary> ReferencedLibraries =>
            Parent switch
            {
                { } => LocalReferencedLibraries.Concat(Parent.ReferencedLibraries),
                _ => LocalReferencedLibraries
            };

        public IEnumerator<IDefinitionElement> GetEnumerator() => LocalSymbols.Values.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
