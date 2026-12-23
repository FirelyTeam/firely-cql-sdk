/*
 * Copyright (c) 2026, Firely, NCQA and contributors
 * See the file CONTRIBUTORS for details.
 *
 * This file is licensed under the BSD 3-Clause license
 * available at https://raw.githubusercontent.com/FirelyTeam/firely-cql-sdk/main/LICENSE
 */

using System.Runtime.CompilerServices;
using Hl7.Cql.Elm;

namespace Hl7.Cql.CqlToElm.Scopes
{
    /// <summary>
    /// Finds the cycles among the expression and function definitions of one library, which CQL does not allow.
    /// </summary>
    /// <remarks>
    /// A definition is built when it is first referenced, so a reference to a definition that is still being built closes a
    /// cycle. Each overload of a function is a definition of its own. The definitions that reach one another through their
    /// references form a group, found with Tarjan's algorithm for strongly connected components, so that a reference within
    /// a cycle can be told from a reference to a cycle by a definition outside it.
    /// </remarks>
    internal sealed class DefinitionCycles
    {
        /// <summary>
        /// The definitions that are in a cycle, of all libraries, since a library can reference a cycle in one it includes.
        /// </summary>
        private static readonly ConditionalWeakTable<IDefinitionElement, object> InCycle = new();

        // The definitions being built, the innermost on top.
        private readonly Stack<Node> building = new();

        // The definitions whose group is not complete yet: those being built, and those built that reach one being built.
        private readonly Stack<Node> open = new();

        private int nextIndex;

        /// <summary>
        /// Builds <paramref name="definition"/> with <paramref name="build"/>, during which a reference to it closes a cycle.
        /// </summary>
        /// <param name="definition">The definition to build.</param>
        /// <param name="declaredType">The type the definition declares, if any.</param>
        /// <param name="build">Builds the definition.</param>
        public T Build<T>(IDefinitionElement definition, TypeSpecifier? declaredType, Func<T> build)
        {
            var node = new Node(definition, declaredType, nextIndex++);
            building.Push(node);
            open.Push(node);
            try
            {
                return build();
            }
            finally
            {
                building.Pop();
                if (node.LowestReached < node.Index)
                    // It reaches a definition still being built, and so does the definition that references it.
                    building.Peek().Reach(node.LowestReached);
                else
                    CloseGroup(node);
            }
        }

        /// <summary>
        /// Whether <paramref name="definition"/> is still being built, so that it cannot be resolved.
        /// </summary>
        /// <param name="definition">The definition referenced.</param>
        /// <param name="declaredType">The type <paramref name="definition"/> declares, if any.</param>
        public bool IsBeingBuilt(IDefinitionElement definition, out TypeSpecifier? declaredType)
        {
            var node = building.FirstOrDefault(n => ReferenceEquals(n.Definition, definition));
            declaredType = node?.DeclaredType;
            return node is not null;
        }

        /// <summary>
        /// Records that the definition being built references <paramref name="definition"/>, which is built or being built.
        /// </summary>
        /// <returns>
        /// Whether the reference is an error: it closes a cycle, or it leads from outside a cycle to a definition in one. Any
        /// other reference within a cycle is none, since the reference that closes the cycle has the error.
        /// </returns>
        public bool AddReference(IDefinitionElement definition)
        {
            if (open.FirstOrDefault(n => ReferenceEquals(n.Definition, definition)) is not { } node)
                return InCycle.TryGetValue(definition, out _);

            building.Peek().Reach(node.Index);
            var closesCycle = building.Contains(node);
            node.IsReferencedWhileBuilt |= closesCycle;
            return closesCycle;
        }

        // Closes the group of definitions that starts at first. A single definition is a cycle only if it references itself.
        private void CloseGroup(Node first)
        {
            var isCycle = open.Peek() != first || first.IsReferencedWhileBuilt;
            Node node;
            do
            {
                node = open.Pop();
                if (isCycle)
                    InCycle.AddOrUpdate(node.Definition, InCycle);
            } while (node != first);
        }

        private sealed class Node(IDefinitionElement definition, TypeSpecifier? declaredType, int index)
        {
            public IDefinitionElement Definition { get; } = definition;
            public TypeSpecifier? DeclaredType { get; } = declaredType;

            /// <summary>The place of the definition in the order in which the definitions were started.</summary>
            public int Index { get; } = index;

            /// <summary>The lowest <see cref="Index"/> of the open definitions this one reaches.</summary>
            public int LowestReached { get; private set; } = index;

            public bool IsReferencedWhileBuilt { get; set; }

            public void Reach(int index) => LowestReached = Math.Min(LowestReached, index);
        }
    }
}
