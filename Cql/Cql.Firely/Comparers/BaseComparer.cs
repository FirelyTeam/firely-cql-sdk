/*
 * Copyright (c) 2025, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Fhir.Model;

namespace Hl7.Cql.Comparers;

internal class BaseComparer(CqlComparers valueComparer) : CqlComparer<Base>, IQuickHashCodeProvider
{
    // The names of the children of an element type that hold a single value and can hold one of a primitive type:
    // those declared as a primitive type, and those declared as a type that a primitive type derives from, as a
    // choice element is. They depend on the type alone, so every comparer reads the same table.
    private static readonly ConcurrentDictionary<Type, string[]> PrimitiveChildNames = new();

    private static string[] FindPrimitiveChildNames(Type type) =>
        ModelInfo.ModelInspector.FindClassMapping(type) is { } mapping
            ?
            [
                .. mapping.PropertyMappings
                    .Where(property => !property.IsCollection && CanHoldPrimitive(property.ImplementingType))
                    .Select(property => property.Name),
            ]
            : [];

    private static bool CanHoldPrimitive(Type declared) =>
        typeof(PrimitiveType).IsAssignableFrom(declared) || declared.IsAssignableFrom(typeof(PrimitiveType));

    /// <inheritdoc />
    protected override int? CompareValues(Base x, Base y, string? precision) =>
        x == y ? 0 :
        valueComparer.Compare(x.EnumerateElements(), y.EnumerateElements(), precision);

    /// <inheritdoc />
    protected override bool? EqualsValues(Base x, Base y, string? precision) =>
        x == y ? true :
        valueComparer.Equals(x.EnumerateElements(), y.EnumerateElements(), precision);

    /// <inheritdoc />
    protected override bool EquivalentValues(Base x, Base y, string? precision) =>
        x == y || valueComparer.Equivalent(x.EnumerateElements(), y.EnumerateElements(), precision);

    /// <summary>
    /// The hash code of an element is made from the names and the hash codes of all its children, in their order.
    /// Two elements that are equal have equal children, so they have the same hash code.
    /// </summary>
    protected override int GetHashCodeValue(Base value)
    {
        HashCode hashCode = new();
        foreach (var (name, child) in value.EnumerateElements())
        {
            hashCode.Add(name);
            hashCode.Add(valueComparer.GetHashCode(child));
        }

        return hashCode.ToHashCode();
    }

    /// <summary>
    /// The quick hash code of an element is made from its children of a primitive type. They are read by name,
    /// without walking all children. Two elements that are equal have equal children, so they
    /// have the same quick hash code, or have none both. An element without such a child gets its full hash code.
    /// </summary>
    public int GetQuickHashCode(object value, out bool isFull)
    {
        // The sums below do not depend on the order of the children, which two element types can declare
        // differently.
        var element = (Base)value;
        var hashCode = 0;
        var found = false;
        var type = element.GetType();
        var names = element is IDynamicType || type.IsCollectible
            ? []
            : PrimitiveChildNames.GetOrAdd(type, static t => FindPrimitiveChildNames(t));
        if (names.Length == 0)
        {
            // A type that the model does not describe has its children walked instead.
            foreach (var (name, child) in element.EnumerateElements())
            {
                if (child is not PrimitiveType)
                    continue;

                found = true;
                hashCode += HashCode.Combine(name, valueComparer.GetHashCode(child));
            }
        }
        else
        {
            foreach (var name in names)
            {
                if (!element.TryGetValue(name, out var child) || child is not PrimitiveType)
                    continue;

                found = true;
                hashCode += HashCode.Combine(name, valueComparer.GetHashCode(child));
            }
        }

        isFull = !found;
        return found ? hashCode : GetHashCode(element);
    }
}
