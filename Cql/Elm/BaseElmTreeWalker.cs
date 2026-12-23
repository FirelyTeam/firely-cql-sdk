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

    /// <summary>
    /// A node on the path from the root, with the property it was reached through and, for an array item, its position.
    /// </summary>
    private readonly record struct Frame(object Node, string? Name, int Index, int Count)
    {
        public string? Path => Count > 0 ? $"{Name}[{Index + 1} of {Count}]" : Name;
    }

    private readonly List<Frame> _parents = new();
    private readonly Dictionary<Type, PropertyInfo[]> _relevantProperties = new();

    protected (object node, string? path)[] GetContextStack() =>
        _parents.Select(f => (f.Node, f.Path)).ToArray();

    public string ContextStackString => string.Join(
        "\n->",
        _parents.Select(f => f.Path is { } path ? $"{path}({f.Node})" : $"{f.Node}"));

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

    private bool IsOnPath(object node)
    {
        foreach (var frame in _parents)
        {
            if (ReferenceEquals(frame.Node, node))
                return true;
        }

        return false;
    }

    private void Walk(object? node, string? name, int index = 0, int count = 0)
    {
        if (node is null)
            return;

        if (!IsRelevant(node.GetType()))
            return;

        if (IsOnPath(node))
            throw new InvalidOperationException("Cycle in ELM graph detected.");

        _parents.Add(new(node, name, index, count));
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
