/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Compiler;

/// <summary>
/// A <see cref="Compiler.LibrarySet"/> together with the cache that resolves the definitions of its libraries.
/// </summary>
/// <param name="LibrarySet">The libraries.</param>
/// <param name="Definitions">Resolves references to the definitions of the libraries in <paramref name="LibrarySet"/>.</param>
internal sealed record LibrarySetWithDefinitions(LibrarySet LibrarySet, LibraryDefinitionCache Definitions)
{
    /// <summary>
    /// Pairs <paramref name="librarySet"/> with a new definition cache over it.
    /// </summary>
    /// <param name="librarySet">The libraries.</param>
    public LibrarySetWithDefinitions(LibrarySet librarySet)
        : this(librarySet, new LibraryDefinitionCache(id => librarySet.GetLibrary(id)))
    {
    }
}
