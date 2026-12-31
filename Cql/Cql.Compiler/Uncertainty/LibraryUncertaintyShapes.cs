/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using Hl7.Cql.Elm;

namespace Hl7.Cql.Compiler.Uncertainty;

/// <summary>The function a call is to, as far as uncertainties are concerned.</summary>
/// <param name="Function">The function, or the first of them when the call can be to more than one.</param>
/// <param name="Library">The shapes of the library that has the function.</param>
/// <param name="Lifted">Whether the call is to the lifted variant of the function.</param>
/// <param name="IsAmbiguous">Whether the call can be to more than one function, and an uncertainty is involved.</param>
internal sealed record UncertaintyCall(FunctionDef Function, LibraryUncertaintyShapes Library, bool Lifted, bool IsAmbiguous)
{
    /// <summary>The shape of what the function returns.</summary>
    public UncertaintyShape? Result => Library.ShapeOf(Function, Lifted);
}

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
    private readonly Dictionary<(Element, bool lifted), UncertaintyCall> _calls = new(ElementComparer.Instance);
    private readonly HashSet<(Element, bool lifted)> _unknowns = new(ElementComparer.Instance);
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

    /// <summary>
    /// The function that <paramref name="call"/> is to, or <see langword="null"/> when it does not resolve.
    /// </summary>
    public UncertaintyCall? CallOf(FunctionRef call, bool lifted) => _calls.GetValueOrDefault((call, lifted));

    /// <summary>
    /// Whether the value of <paramref name="element"/>, or a value in it, can be null because it was calculated from an
    /// uncertainty of more than one value, as <c>ToDecimal</c> of one is.
    /// </summary>
    public bool CanBeUnknown(Element element, bool lifted = false) => _unknowns.Contains((element, lifted));

    /// <summary>Whether no value in the library holds an uncertainty.</summary>
    public bool IsEmpty => _shapes.Count == 0;

    /// <summary>Whether <paramref name="function"/> has an operand that can hold an uncertainty, and a body to compute with it.</summary>
    public static bool IsLiftable(FunctionDef function) =>
        function is { external: false, expression: not null }
        && function.Operands.Any(operand => UncertaintyShape.Lift(operand.GetTypeSpecifier()) is not null);

    /// <summary>
    /// The name of the method for the lifted variant of the function <paramref name="name"/>. The generated class has a
    /// method for every definition, so the name is extended until no definition of the library has it.
    /// </summary>
    public string LiftedName(string name)
    {
        _memberNames ??= (library.statements ?? []).Cast<IDefinitionElement>()
                         .Concat(library.parameters ?? [])
                         .Concat(library.codes ?? [])
                         .Concat(library.codeSystems ?? [])
                         .Concat(library.concepts ?? [])
                         .Concat(library.valueSets ?? [])
                         .Select(definition => IdentifierNormalizer.Normalize(definition.Name))
                         .ToHashSet(StringComparer.Ordinal);

        var lifted = $"{name}__Uncertain";
        while (_memberNames.Contains(IdentifierNormalizer.Normalize(lifted)))
            lifted += "_";
        return lifted;
    }

    private HashSet<string>? _memberNames;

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

    /// <summary>Adds that the value of <paramref name="element"/> can be unknown; true when that is new.</summary>
    internal bool AddUnknown(Element element, bool lifted) => _unknowns.Add((element, lifted));

    internal void AddCall(FunctionRef call, bool lifted, UncertaintyCall target) => _calls[(call, lifted)] = target;

    private sealed class ElementComparer : IEqualityComparer<(Element element, bool lifted)>
    {
        public static readonly ElementComparer Instance = new();

        public bool Equals((Element element, bool lifted) x, (Element element, bool lifted) y) =>
            ReferenceEquals(x.element, y.element) && x.lifted == y.lifted;

        public int GetHashCode((Element element, bool lifted) key) =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(key.element), key.lifted);
    }
}
