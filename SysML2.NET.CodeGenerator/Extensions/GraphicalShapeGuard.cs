// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeGuard.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// A test on the element a shape presents, which holds when any of its conditions holds and selects that shape over the others for the same metaclass.
    /// </summary>
    public sealed class GraphicalShapeGuard
    {
        /// <summary>
        /// The separator between the conditions of a guard.
        /// </summary>
        private const string ConditionSeparator = " or ";

        /// <summary>
        /// Initializes a new instance of the <see cref="GraphicalShapeGuard" /> class.
        /// </summary>
        /// <param name="conditions">The conditions, any of which satisfies the guard.</param>
        private GraphicalShapeGuard(IReadOnlyList<GraphicalShapeCondition> conditions)
        {
            this.Conditions = conditions;
        }

        /// <summary>
        /// Gets the conditions, any of which satisfies the guard.
        /// </summary>
        public IReadOnlyList<GraphicalShapeCondition> Conditions { get; }

        /// <summary>
        /// Reads a guard written in the form <see cref="ToString" /> returns.
        /// </summary>
        /// <param name="guard">The guard, one condition or several joined by <c>or</c>, such as <c>isReference = false or owningType is empty</c>.</param>
        /// <returns>The <see cref="GraphicalShapeGuard" />.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="guard" /> is null.</exception>
        /// <exception cref="FormatException">Thrown when a part of <paramref name="guard" /> is not a condition.</exception>
        public static GraphicalShapeGuard Parse(string guard)
        {
            ArgumentNullException.ThrowIfNull(guard);

            return new GraphicalShapeGuard([..guard.Split(ConditionSeparator).Select(GraphicalShapeCondition.Parse)]);
        }

        /// <summary>
        /// Returns the guard as text.
        /// </summary>
        /// <returns>The conditions joined by <c>or</c>.</returns>
        public override string ToString() => string.Join(ConditionSeparator, this.Conditions);
    }
}
