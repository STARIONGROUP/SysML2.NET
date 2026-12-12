// ------------------------------------------------------------------------------------------------
// <copyright file="GraphicalShapeConditionKind.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.CodeGenerator.Extensions
{
    /// <summary>
    /// The test a <see cref="GraphicalShapeCondition" /> applies to the property it names.
    /// </summary>
    public enum GraphicalShapeConditionKind
    {
        /// <summary>
        /// The property equals a Boolean value or an enumeration literal.
        /// </summary>
        Is,

        /// <summary>
        /// The property differs from a Boolean value or an enumeration literal.
        /// </summary>
        IsNot,

        /// <summary>
        /// The property holds no value.
        /// </summary>
        IsEmpty,

        /// <summary>
        /// The property holds at least one value.
        /// </summary>
        IsNotEmpty,

        /// <summary>
        /// The property holds no more values than a given count.
        /// </summary>
        HasAtMost,

        /// <summary>
        /// The property holds an instance of a given metaclass.
        /// </summary>
        IsKindOf,

        /// <summary>
        /// The property holds no instance of a given metaclass.
        /// </summary>
        IsNotKindOf
    }
}
