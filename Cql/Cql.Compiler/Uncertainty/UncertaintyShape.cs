/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Compiler.Uncertainty;

using Hl7.Cql.Elm;

/// <summary>
/// Where a value can hold an uncertainty: a range of Integers that results from comparing imprecise dates and times.
/// The type of such a value in the ELM is still Integer, so its shape is what tells it from a plain Integer.
/// A value that holds no uncertainty has no shape (<see langword="null"/>).
/// </summary>
/// <remarks>
/// A shape says what a value may hold, not what it holds: an uncertainty that turns out to be one value still has a
/// shape. An interval never holds an uncertainty, because its bounds are single values.
/// </remarks>
internal abstract record UncertaintyShape
{
    /// <summary>A shape nested deeper than this is <see cref="Any"/>, which bounds how far a recursive function grows it.</summary>
    private const int MaxDepth = 16;

    /// <summary>The value itself is an uncertainty.</summary>
    public static readonly UncertaintyShape Uncertain = new UncertainShape();

    /// <summary>
    /// A value whose type leaves open what it holds, a choice or Any, and that can hold an uncertainty at any place.
    /// </summary>
    public static readonly UncertaintyShape Any = new AnyShape();

    private UncertaintyShape() { }

    private int Depth { get; init; }

    /// <summary>The shape of a list with elements of the shape <paramref name="element"/>.</summary>
    public static UncertaintyShape? ListOf(UncertaintyShape? element) =>
        element switch
        {
            null                      => null,
            { Depth: >= MaxDepth }    => Any,
            _                         => new ListShape(element) { Depth = element.Depth + 1 },
        };

    /// <summary>The shape of a tuple with elements of the shapes in <paramref name="elements"/>.</summary>
    public static UncertaintyShape? TupleOf(IEnumerable<(string Name, UncertaintyShape? Shape)> elements)
    {
        var shapes = ImmutableSortedDictionary.CreateBuilder<string, UncertaintyShape>(StringComparer.Ordinal);
        foreach (var (name, shape) in elements)
        {
            if (Join(shapes.GetValueOrDefault(name), shape) is { } joined)
                shapes[name] = joined;
        }

        if (shapes.Count == 0)
            return null;

        var depth = shapes.Values.Max(shape => shape.Depth);
        return depth >= MaxDepth ? Any : new TupleShape(shapes.ToImmutable()) { Depth = depth + 1 };
    }

    /// <summary>The shape of a value that is either of the two.</summary>
    public static UncertaintyShape? Join(UncertaintyShape? left, UncertaintyShape? right) =>
        (left, right) switch
        {
            (null, _)                        => right,
            (_, null)                        => left,
            (ListShape l, ListShape r)       => ListOf(Join(l.Element, r.Element)),
            (TupleShape l, TupleShape r)     => TupleOf([..l.Entries, ..r.Entries]),
            _ when left.Equals(right)        => left,
            _                                => Any,
        };

    /// <summary>The shape of an element of a list of the shape <paramref name="list"/>.</summary>
    public static UncertaintyShape? ElementOf(UncertaintyShape? list) =>
        list switch
        {
            ListShape { Element: var element } => element,
            AnyShape                           => Any,
            _                                  => null,
        };

    /// <summary>
    /// The shape of what <paramref name="path"/> reads from a value of the shape <paramref name="source"/>. A path over
    /// a list reads it from each element.
    /// </summary>
    public static UncertaintyShape? ReadPath(UncertaintyShape? source, string path)
    {
        switch (source)
        {
            case AnyShape:
                return Any;

            case ListShape list:
                return ListOf(ReadPath(list.Element, path));

            case TupleShape tuple:
                if (tuple.Elements.TryGetValue(path, out var element))
                    return element;
                var end = path.IndexOfAny(['.', '[']);
                if (end <= 0 || !tuple.Elements.TryGetValue(path[..end], out element))
                    return null;
                var rest = path[end..];
                if (rest[0] == '[')
                {
                    element = ElementOf(element);
                    rest = rest[(rest.IndexOf(']') + 1)..];
                }
                rest = rest.TrimStart('.');
                return rest.Length == 0 ? element : ReadPath(element, rest);

            default:
                return null;
        }
    }

    /// <summary>
    /// The part of <paramref name="shape"/> that a value of the ELM type <paramref name="type"/> can have, which is all
    /// of it when the type is unknown.
    /// </summary>
    public static UncertaintyShape? Conform(UncertaintyShape? shape, TypeSpecifier? type) =>
        (shape, type = Simplified(type)) switch
        {
            (null, _)                                      => null,
            (_, null)                                      => shape,
            (AnyShape, _)                                  => Lift(type),
            (_, ChoiceTypeSpecifier)                       => Lift(type),
            (_, NamedTypeSpecifier) when IsAny(type)       => Any,
            (UncertainShape, NamedTypeSpecifier)           => Lift(type),
            (ListShape l, ListTypeSpecifier list)          => ListOf(Conform(l.Element, list.elementType)),
            (TupleShape t, TupleTypeSpecifier tuple)       => TupleOf(
                ElementsOf(tuple).Select(e => (e.name, Conform(t.Elements.GetValueOrDefault(e.name), TypeOf(e))))),
            _                                              => null,
        };

    /// <summary>The shape of a value of the ELM type <paramref name="type"/> that holds an uncertainty wherever it can.</summary>
    public static UncertaintyShape? Lift(TypeSpecifier? type) =>
        (type = Simplified(type)) switch
        {
            _ when type == SystemTypes.IntegerType     => Uncertain,
            _ when IsAny(type)                         => Any,
            ListTypeSpecifier list                     => ListOf(Lift(list.elementType)),
            TupleTypeSpecifier tuple                   => TupleOf(ElementsOf(tuple).Select(e => (e.name, Lift(TypeOf(e))))),
            ChoiceTypeSpecifier choice                 => AlternativesOf(choice).Any(t => Lift(t) is not null) ? Any : null,
            _                                          => null,
        };

    /// <summary>A choice between a type and itself, which a translator can write, is that type.</summary>
    public static TypeSpecifier? Simplified(TypeSpecifier? type) =>
        type is ChoiceTypeSpecifier choice && AlternativesOf(choice) is [var first, .. var others] && others.All(other => other == first)
            ? Simplified(first)
            : type;

    private static bool IsAny(TypeSpecifier? type) => type == SystemTypes.AnyType;

    private static TupleElementDefinition[] ElementsOf(TupleTypeSpecifier tuple) => tuple.element ?? [];

    // ELM has an older name for these two, which a library may still use.
    private static TypeSpecifier? TypeOf(TupleElementDefinition element) => element.elementType ?? element.type;

    private static TypeSpecifier[] AlternativesOf(ChoiceTypeSpecifier choice) => choice.choice is { Length: > 0 } alternatives ? alternatives : choice.type ?? [];

    private sealed record UncertainShape : UncertaintyShape
    {
        public override string ToString() => nameof(Uncertain);
    }

    private sealed record AnyShape : UncertaintyShape
    {
        public override string ToString() => nameof(Any);
    }

    /// <summary>A list with elements that hold an uncertainty.</summary>
    internal sealed record ListShape(UncertaintyShape Element) : UncertaintyShape
    {
        public override string ToString() => $"List<{Element}>";
    }

    /// <summary>A tuple; <see cref="Elements"/> has only the elements that hold an uncertainty.</summary>
    internal sealed record TupleShape(ImmutableSortedDictionary<string, UncertaintyShape> Elements) : UncertaintyShape
    {
        internal IEnumerable<(string Name, UncertaintyShape? Shape)> Entries =>
            Elements.Select(e => (e.Key, (UncertaintyShape?)e.Value));

        public bool Equals(TupleShape? other) => other is not null && Elements.SequenceEqual(other.Elements);

        public override int GetHashCode() =>
            Elements.Aggregate(0, (hash, element) => HashCode.Combine(hash, element.Key, element.Value));

        public override string ToString() => $"Tuple{{{string.Join(", ", Elements.Select(e => $"{e.Key}: {e.Value}"))}}}";
    }
}
