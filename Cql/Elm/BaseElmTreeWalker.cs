/*
 * Copyright (c) 2024, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

namespace Hl7.Cql.Elm;

/// <summary>
/// A walker that does a depth-first traversal of a tree and calls a visitor function for each node.
/// </summary>
internal abstract class BaseElmTreeWalker
{
    public virtual void Start(object root)
    {
        if (_parents.Count > 0)
            throw new InvalidOperationException("Only one concurrent process allowed.");
        Walk(root, null!);
    }

    /// <summary>
    /// Determine whether a node of a given type should be walked into.
    /// </summary>
    protected virtual bool IsRelevant(Type nodeType)
    {
        if (nodeType.IsAssignableTo(typeof(Element)) || nodeType.Assembly == typeof(Element).Assembly)
        {
            return true;
        }
        else if (nodeType.IsArray)
        {
            var elementType = nodeType.GetElementType()!;
            return IsRelevant(elementType);
        }

        return false;
    }

    /// <summary>
    /// Process a node that we have walked into.
    /// </summary>
    protected abstract bool Process(object node);

    private readonly List<(object node, string? name, int index, int count)> _parents = new();
    private readonly Dictionary<Type, PropertyInfo[]> _relevantProperties = new();

    private static string? PathOf((object node, string? name, int index, int count) frame) =>
        frame.count > 0 ? $"{frame.name}[{frame.index + 1} of {frame.count}]" : frame.name;

    protected (object node, string? path)[] GetContextStack() =>
        _parents.Select(f => (f.node, PathOf(f))).ToArray();

    public string ContextStackString => string.Join(
        "\n->",
        _parents
            .Select(f => (f.node, path: PathOf(f)) switch
            {
                ({} o, null) => $"{o}",
                ({} o, {} p) => $"{p}({o})",
            }));

    private PropertyInfo[] RelevantProperties(Type type)
    {
        if (!_relevantProperties.TryGetValue(type, out var properties))
        {
            properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                             .Where(p => p.CanRead && IsRelevant(p.PropertyType))
                             .ToArray();
            _relevantProperties.Add(type, properties);
        }

        return properties;
    }

    private void Walk(object? node, string? name, int index = 0, int count = 0)
    {
        if (node is null)
            return;

        if (!IsRelevant(node.GetType()))
            return;

        for (int i = 0; i < _parents.Count; i++)
        {
            if (ReferenceEquals(_parents[i].node, node))
                throw new InvalidOperationException("Cycle in ELM graph detected.");
        }

        _parents.Add((node, name, index, count));
        try
        {
            if (Process(node))
                return;

            foreach (var property in RelevantProperties(node.GetType()))
            {
                switch (property.GetValue(node))
                {
                    case null:
                    case string:
                        break;

                    case Array array:
                    {
                        for (int i = 0; i < array.Length; i++)
                            Walk(array.GetValue(i), property.Name, i, array.Length);

                        break;
                    }

                    case IEnumerable:
                    {
                        throw new NotSupportedException();
                    }

                    case { } value:
                    {
                        Walk(value, property.Name);
                        break;
                    }
                }
            }
        }
        finally
        {
            _parents.RemoveAt(_parents.Count-1);
        }
    }
}
