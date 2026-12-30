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
internal sealed record LibrarySetWithDefinitions
{
    /// <summary>
    /// Pairs <paramref name="librarySet"/> with a new definition cache over it.
    /// </summary>
    /// <param name="librarySet">The libraries.</param>
    public LibrarySetWithDefinitions(LibrarySet librarySet)
    {
        LibrarySet = librarySet;
        Definitions = new LibraryDefinitionCache(id => librarySet.GetLibrary(id));
    }

    /// <summary>The libraries.</summary>
    public LibrarySet LibrarySet { get; }

    /// <summary>Resolves references to the definitions of the libraries in <see cref="LibrarySet"/>.</summary>
    public LibraryDefinitionCache Definitions { get; }
}
