/*
 * Copyright (c) 2024, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Compiler.Preprocessing;
using Hl7.Cql.Exceptions;
using Hl7.Cql.Elm;

namespace Hl7.Cql.Compiler;

/// <summary>
/// Resolves references to the definitions of libraries, indexing each library the first time it is used.
/// </summary>
/// <param name="getLibrary">Gets a library by its versioned identifier; used to follow an include alias.</param>
internal class LibraryDefinitionCache(Func<string, Library?> getLibrary)
{
    /// <summary>
    /// Given a reference that appears in a library, this method will attempt to resolve the definition.
    /// </summary>
    /// <param name="refContext">The library where <paramref name="reference"/> was found.</param>
    /// <param name="reference">The reference to resolve</param>
    /// <param name="def">The resolved definition, or null if resolution failed.</param>
    /// <typeparam name="TDefinition">The type of definition to resolve.</typeparam>
    public bool TryResolveDefinition<TDefinition>(
        Library refContext,
        IReferenceElement reference,
        [NotNullWhen(true)] out TDefinition? def)
        where TDefinition : IDefinitionElement
    {
        var libraryName = reference is IGetLibraryName gln ? gln.libraryName : null;
        def = default;

        return reference.name is not null && TryResolveDefinition(refContext, reference.name, libraryName, out def);
    }

    /// <summary>
    /// Given a reference that appears in a library, this method will attempt to resolve the definition,
    /// also returning the library in which the definition was found.
    /// </summary>
    /// <param name="refContext">The library where <paramref name="reference"/> was found.</param>
    /// <param name="reference">The reference to resolve.</param>
    /// <param name="def">The resolved definition, or null if resolution failed.</param>
    /// <param name="defLibrary">The library where the definition was found.</param>
    /// <typeparam name="TDefinition">The type of definition to resolve.</typeparam>
    public bool TryResolveDefinition<TDefinition>(
        Library refContext,
        IReferenceElement reference,
        [NotNullWhen(true)] out TDefinition? def,
        out Library defLibrary)
        where TDefinition : IDefinitionElement
    {
        var libraryAlias = reference is IGetLibraryName gln ? gln.libraryName : null;
        def = default;
        defLibrary = refContext;

        return reference.name is not null && TryResolveDefinition(refContext, reference.name, libraryAlias, out def, out defLibrary);
    }

    /// <summary>
    /// Given a reference that appears in a library, this method will attempt to resolve the definition.
    /// </summary>
    /// <param name="refContext">The library where the reference was found.</param>
    /// <param name="name">The name of the definition to resolve.</param>
    /// <param name="libraryAlias">Qualifier alias for the name, or null if unqualified.</param>
    /// <param name="def">The resolved definition, or null if resolution failed.</param>
    /// <typeparam name="TDefinition">The type of definition to resolve.</typeparam>
    public bool TryResolveDefinition<TDefinition>(
        Library refContext,
        string name, string? libraryAlias,
        [NotNullWhen(true)] out TDefinition? def)
        where TDefinition : IDefinitionElement
    {
        var cache = GetLibraryCache(refContext, libraryAlias);
        return cache.TryResolveDefinition(name, out def);
    }

    public bool TryResolveDefinition<TDefinition>(
        Library refContext,
        string name, string? libraryAlias,
        [NotNullWhen(true)] out TDefinition? def,
        out Library defLibrary)
        where TDefinition : IDefinitionElement
    {
        var (cache, resolvedLibrary) = GetLibraryAndCache(refContext, libraryAlias);
        defLibrary = resolvedLibrary;
        return cache.TryResolveDefinition(name, out def);
    }

    // Indexed by library name and version
    private readonly ConcurrentDictionary<string, LibraryCache> _cachedLibraries = new();

    private LibraryCache GetLibraryCache(Library library)
    {
        return _cachedLibraries.GetOrAdd(library.VersionedLibraryIdentifier, buildCache);
        LibraryCache buildCache(string _) => LibraryCache.Build(library);
    }

    private LibraryCache GetLibraryCache(Library context, string? libraryAlias)
        => GetLibraryAndCache(context, libraryAlias).cache;

    private (LibraryCache cache, Library resolvedLibrary) GetLibraryAndCache(Library context, string? libraryAlias)
    {
        if (libraryAlias is null)
            return (GetLibraryCache(context), context);

        // If a library alias is provided, we need to return the cache for
        // the alias, as defined in the includes in the context Library.
        var contextCache = GetLibraryCache(context);
        if (!contextCache.TryResolveDefinition<IncludeDef>(libraryAlias, out var includeDef))
            throw new LibraryAliasUnresolvedError(context, libraryAlias).ToException();

        var aliasedLibrary = getLibrary(includeDef.VersionedLibraryIdentifier)!;

        return (GetLibraryCache(aliasedLibrary), aliasedLibrary);
    }

    private record LibraryCache
    {
        public static LibraryCache Build(Library library)
        {
            var cache = new LibraryCache();

            Index(cache.GetIndexForType<IncludeDef>(), library, library.includes);
            Index(cache.GetIndexForType<CodeSystemDef>(), library, library.codeSystems);
            Index(cache.GetIndexForType<ValueSetDef>(), library, library.valueSets);
            Index(cache.GetIndexForType<CodeDef>(), library, library.codes);
            Index(cache.GetIndexForType<ConceptDef>(), library, library.concepts);

            // Give expressions and functions a separate namespace.
            var expressionDefs = library.statements?.Where(s => s.GetType() == typeof(ExpressionDef)).ToArray();
            Index(cache.GetIndexForType<ExpressionDef>(), library, expressionDefs);

            var functionDefs = library.statements?.OfType<FunctionDef>().Cast<IFunctionElement>().ToArray();
            Index(cache.GetIndexForType<IFunctionElement>(), library, functionDefs);

            return cache;
        }

        public bool TryResolveDefinition<T>(string name, [NotNullWhen(true)] out T? def)
            where T : IDefinitionElement =>
            GetIndexForType<T>().TryGetValue(name, out def);

        private LibraryCache()
        {
            // Nothing
        }

        private readonly Dictionary<Type, object> _cache = new();

        private IDictionary<string, T> GetIndexForType<T>()
        {
            if (_cache.TryGetValue(typeof(T), out var index))
                return (IDictionary<string, T>)index;

            var newIndex = new Dictionary<string, T>();
            _cache.Add(typeof(T), newIndex);

            return newIndex;
        }

        private static void Index<T>(
            IDictionary<string, T> result,
            Library library,
            T[]? definitions) where T : IDefinitionElement
        {
            if (definitions is not { Length: > 0 })
                return;

            foreach (var definition in definitions)
            {
                if (result.TryAdd(
                        definition.Name ?? throw new LibraryDefinitionHasNoName(library, definition).ToException(),
                        definition)) continue;

                // We have a duplicate, this is ok for functions (=overloads), otherwise report
                // an error.
                if (definition is not FunctionDef expr || result[definition.Name] is not IFunctionElement existing)
                    throw new LibraryHasDuplicateDefinition(library, definition).ToException();

                // A library that was not preprocessed can declare a function twice with the same operand types:
                // keep the first, as DuplicateOverloadCorrector does, or reject the pair if they differ.
                if (FindSameSignature(existing, expr) is { } first)
                {
                    if (DuplicateOverloadCorrector.FindDifference(first, expr) is { } difference)
                        throw new LibraryHasConflictingOverloads(library, first, expr, difference).ToException();
                    continue;
                }

                if (existing is OverloadedFunctionDef methodGroup)
                {
                    // We have another overload for a MethodGroup, add it to the method group.
                    methodGroup.Add(expr);
                }
                else
                {
                    // We have the first overload, convert the ExpressionDef to a MethodGroup
                    // and add both methods
                    var newGroup = OverloadedFunctionDef.Create(existing, expr);
                    result[definition.Name] = (T)(object)newGroup;
                }
            }
        }

        private static FunctionDef? FindSameSignature(IFunctionElement existing, FunctionDef function) =>
            (existing is OverloadedFunctionDef group ? group.Functions : [(IHasSignature)existing])
            .OfType<FunctionDef>()
            .FirstOrDefault(f => ExpressionSignatureComparer.Instance.Equals(f, function));
    }
}