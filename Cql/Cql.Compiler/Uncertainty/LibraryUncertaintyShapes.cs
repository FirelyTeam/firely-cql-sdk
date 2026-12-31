/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.Compiler.Uncertainty;

/// <summary>
/// The <see cref="UncertaintyShape"/>s of the values in one library, as <see cref="UncertaintyAnalyzer"/> found them.
/// </summary>
/// <remarks>
/// A function has two sets of shapes. In the plain one every operand is a single value. In the lifted one every operand
/// holds an uncertainty wherever its type allows it; it applies to a call that passes an uncertainty, and exists only
/// for a function that <see cref="IsLiftable"/>. An expression definition has the plain set only.
/// </remarks>
internal sealed class LibraryUncertaintyShapes(Library library)
{
    private readonly Dictionary<(Element, bool lifted), UncertaintyShape> _shapes = new(ElementComparer.Instance);
    private readonly ILookup<string?, ExpressionDef> _expressions = (library.statements ?? [])
        .Where(statement => statement is not FunctionDef)
        .ToLookup(statement => (string?)statement.name);
    private readonly ILookup<string?, FunctionDef> _functions = (library.statements ?? [])
        .OfType<FunctionDef>()
        .ToLookup(function => (string?)function.name);

    /// <summary>
    /// The shape of the value of <paramref name="element"/>, or <see langword="null"/> when it holds no uncertainty.
    /// The element is an expression, a definition (its result), a query source or relationship (one element of it), a let
    /// or return clause, or an aggregate clause (its accumulator).
    /// </summary>
    public UncertaintyShape? ShapeOf(Element element, bool lifted = false) => _shapes.GetValueOrDefault((element, lifted));

    /// <summary>Whether no value in the library holds an uncertainty.</summary>
    public bool IsEmpty => _shapes.Count == 0;

    /// <summary>Whether <paramref name="function"/> has an operand that can hold an uncertainty, and a body to compute with it.</summary>
    public static bool IsLiftable(FunctionDef function) =>
        function is { external: false, expression: not null }
        && function.Operands.Any(operand => UncertaintyShape.Lift(operand.GetTypeSpecifier()) is not null);

    internal IEnumerable<ExpressionDef> ExpressionsNamed(string? name) => _expressions[name];

    /// <summary>
    /// The functions that a call can be to: the one with the operand types <paramref name="signature"/>, or every one
    /// with that number of operands when the types do not decide it.
    /// </summary>
    internal IReadOnlyCollection<FunctionDef> FunctionsNamed(string? name, IReadOnlyList<TypeSpecifier?> signature)
    {
        var candidates = _functions[name].Where(function => function.Operands.Count() == signature.Count).ToArray();
        if (candidates.Length < 2)
            return candidates;

        var exact = candidates
            .Where(function => function.Operands.Select(operand => operand.GetTypeSpecifier()).SequenceEqual(signature))
            .ToArray();
        return exact.Length > 0 ? exact : candidates;
    }

    /// <summary>Adds <paramref name="shape"/> to what <paramref name="element"/> can be; true when that is new.</summary>
    internal bool Add(Element element, bool lifted, UncertaintyShape? shape)
    {
        if (shape is null)
            return false;

        var known = ShapeOf(element, lifted);
        var joined = UncertaintyShape.Join(known, shape)!;
        if (joined.Equals(known))
            return false;

        _shapes[(element, lifted)] = joined;
        return true;
    }

    private sealed class ElementComparer : IEqualityComparer<(Element element, bool lifted)>
    {
        public static readonly ElementComparer Instance = new();

        public bool Equals((Element element, bool lifted) x, (Element element, bool lifted) y) =>
            ReferenceEquals(x.element, y.element) && x.lifted == y.lifted;

        public int GetHashCode((Element element, bool lifted) key) =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(key.element), key.lifted);
    }
}
