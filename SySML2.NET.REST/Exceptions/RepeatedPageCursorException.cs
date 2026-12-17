// ------------------------------------------------------------------------------------------------
// <copyright file="RepeatedPageCursorException.cs" company="Starion Group S.A.">
//
//   Copyright (C) 2022-2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace SysML2.NET.REST.Exceptions
{
    using System;

    /// <summary>
    /// The exception thrown when the server repeats a page cursor
    /// </summary>
    public class RepeatedPageCursorException : InvalidOperationException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RepeatedPageCursorException"/> class
        /// </summary>
        public RepeatedPageCursorException()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RepeatedPageCursorException"/> class with a specified error message
        /// </summary>
        /// <param name="message">
        /// The message that describes the error
        /// </param>
        public RepeatedPageCursorException(string message) : base(message)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RepeatedPageCursorException"/> class with a specified error message and the exception that caused it
        /// </summary>
        /// <param name="message">
        /// The message that describes the error
        /// </param>
        /// <param name="innerException">
        /// The exception that is the cause of this exception, or <c>null</c> when none is specified
        /// </param>
        public RepeatedPageCursorException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
