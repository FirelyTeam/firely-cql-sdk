/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Comparers;
using Hl7.Cql.Primitives;

namespace Hl7.Cql.ValueSets;

/// <summary>
/// The codes of a value set by code and code system, for a membership test that takes the code and the code system
/// as strings.
/// </summary>
/// <remarks>
/// The index answers as a set of the codes under the equivalence of <see cref="CqlCodeCqlComparer.OrdinalIgnoreCase"/>
/// does: two codes are compared ignoring case, and so are two code systems. An absent code system is equal to an
/// absent one only. Version and display take no part.
/// </remarks>
internal sealed class SystemAndCodeIndex
{
    // A code keeps its code systems in an array up to this number of them, and in a set above it.
    private const int MaxSystemsInArray = 8;

    // The code systems of each code. The value is null for a code whose one entry has no code system, a string for
    // a code in one code system, a string?[] for a code in a few, and a HashSet<string?> for a code in many. An
    // absent code system is a null element of the array or the set.
    private readonly Dictionary<string, object?> _systemsByCode = new(StringComparer.OrdinalIgnoreCase);

    // The code systems of the entries without a code, an absent one as an empty one, and anySystem when there is
    // such an entry. The comparer treats an entry without a code as null whatever its code system is, and a set
    // under the comparer tells such entries apart by a hash code that takes an absent code system as an empty one.
    private readonly HashSet<string> _systemsWithoutCode = new(StringComparer.OrdinalIgnoreCase);

    private readonly string _anySystem;

    /// <summary>
    /// Creates the index of <paramref name="contents"/>.
    /// </summary>
    /// <param name="contents">The codes of the value set.</param>
    /// <param name="anySystem">The code system of a test that every code system of an entry matches.</param>
    public SystemAndCodeIndex(IEnumerable<CqlCode> contents, string anySystem)
    {
        _anySystem = anySystem;

        foreach (var entry in contents)
        {
            if (entry.code is { } code)
            {
                Add(code, entry.system);
            }
            else
            {
                _systemsWithoutCode.Add(entry.system ?? string.Empty);
                _systemsWithoutCode.Add(anySystem);
            }
        }
    }

    /// <summary>
    /// Whether the value set holds <paramref name="code"/> in <paramref name="system"/>.
    /// </summary>
    public bool Contains(string? system, string? code)
    {
        if (code is null)
            return _systemsWithoutCode.Contains(system ?? string.Empty);

        if (!_systemsByCode.TryGetValue(code, out var systems))
            return false;

        return system == _anySystem || HoldsSystem(systems, system);
    }

    private static bool HoldsSystem(object? systems, string? system)
    {
        switch (systems)
        {
            case HashSet<string?> many:
                return many.Contains(system);

            case string?[] few:
                foreach (var held in few)
                {
                    if (StringComparer.OrdinalIgnoreCase.Equals(held, system))
                        return true;
                }

                return false;

            default:
                return StringComparer.OrdinalIgnoreCase.Equals(systems as string, system);
        }
    }

    private void Add(string code, string? system)
    {
        if (!_systemsByCode.TryGetValue(code, out var systems))
        {
            _systemsByCode.Add(code, system);
            return;
        }

        if (HoldsSystem(systems, system))
            return;

        switch (systems)
        {
            case HashSet<string?> many:
                many.Add(system);
                break;

            case string?[] { Length: < MaxSystemsInArray } few:
                _systemsByCode[code] = (string?[])[.. few, system];
                break;

            case string?[] few:
                _systemsByCode[code] = new HashSet<string?>(few, StringComparer.OrdinalIgnoreCase) { system };
                break;

            default:
                _systemsByCode[code] = (string?[])[systems as string, system];
                break;
        }
    }
}
