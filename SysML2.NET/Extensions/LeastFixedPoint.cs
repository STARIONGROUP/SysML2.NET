// ------------------------------------------------------------------------------------------------
// <copyright file="LeastFixedPoint.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Evaluates predicates that are defined in terms of themselves, without recursion.
    /// </summary>
    internal static class LeastFixedPoint
    {
        /// <summary>
        /// Determines whether a predicate holds for a node; a node that depends only on itself does not satisfy it.
        /// </summary>
        /// <typeparam name="TNode">The type of the nodes</typeparam>
        /// <param name="root">The node to evaluate</param>
        /// <param name="queryAlternatives">
        /// Returns the alternatives of a node: the predicate holds for it when it holds for every node of at least one of them
        /// </param>
        /// <returns>True when the predicate holds for the <paramref name="root"/></returns>
        internal static bool Holds<TNode>(TNode root, Func<TNode, IEnumerable<IReadOnlyCollection<TNode>>> queryAlternatives)
        {
            var dependents = new Dictionary<TNode, List<Alternative<TNode>>> { [root] = [] };
            var unexplored = new Queue<TNode>([root]);
            var satisfied = new HashSet<TNode>();
            var unpropagated = new Queue<TNode>();

            while (unexplored.TryDequeue(out var node))
            {
                foreach (var requiredNodes in queryAlternatives(node))
                {
                    var alternative = new Alternative<TNode>(node, requiredNodes.Count);

                    if (requiredNodes.Count == 0 && satisfied.Add(node))
                    {
                        unpropagated.Enqueue(node);
                    }

                    foreach (var requiredNode in requiredNodes)
                    {
                        if (!dependents.TryGetValue(requiredNode, out var requiredNodeDependents))
                        {
                            requiredNodeDependents = [];
                            dependents.Add(requiredNode, requiredNodeDependents);
                            unexplored.Enqueue(requiredNode);
                        }

                        requiredNodeDependents.Add(alternative);
                    }
                }
            }

            while (!satisfied.Contains(root) && unpropagated.TryDequeue(out var node))
            {
                foreach (var alternative in dependents[node].Where(alternative => --alternative.PendingCount == 0 && satisfied.Add(alternative.Node)))
                {
                    unpropagated.Enqueue(alternative.Node);
                }
            }

            return satisfied.Contains(root);
        }

        /// <summary>
        /// One alternative that satisfies a node.
        /// </summary>
        /// <typeparam name="TNode">The type of the nodes</typeparam>
        private sealed class Alternative<TNode>
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="Alternative{TNode}"/> class.
            /// </summary>
            /// <param name="node">The node this alternative satisfies</param>
            /// <param name="pendingCount">The number of nodes it requires</param>
            internal Alternative(TNode node, int pendingCount)
            {
                this.Node = node;
                this.PendingCount = pendingCount;
            }

            /// <summary>
            /// Gets the node this alternative satisfies.
            /// </summary>
            internal TNode Node { get; }

            /// <summary>
            /// Gets or sets the number of required nodes not known to be satisfied.
            /// </summary>
            internal int PendingCount { get; set; }
        }
    }
}
