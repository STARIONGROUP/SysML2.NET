// ------------------------------------------------------------------------------------------------
// <copyright file="DerivationGuard.cs" company="Starion Group S.A.">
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
    using System.Runtime.CompilerServices;
    using System.Runtime.ExceptionServices;
    using System.Threading;

    /// <summary>
    /// Keeps mutually recursive derivations from exhausting the stack, on circular as well as on deeply nested models.
    /// </summary>
    internal static class DerivationGuard
    {
        /// <summary>
        /// The stack size, in bytes, of a thread that continues a derivation.
        /// </summary>
        private const int ContinuationStackSize = 16 * 1024 * 1024;

        /// <summary>
        /// The state of the computation running on this thread, shared with the threads that continue it.
        /// </summary>
        [ThreadStatic]
        private static ComputationState current;

        /// <summary>
        /// Gets a value indicating whether the current thread has enough stack left to compute a derivation in place.
        /// </summary>
        internal static bool HasSufficientStack => RuntimeHelpers.TryEnsureSufficientExecutionStack();

        /// <summary>
        /// Gets the number of reentrant derivations met so far; a result is provisional when this changes while it is computed.
        /// </summary>
        internal static int ReentryCount => current?.ReentrantDerivationCount ?? 0;

        /// <summary>
        /// Marks a derivation as being computed until the returned <see cref="Activation"/> is disposed.
        /// </summary>
        /// <param name="declaringType">The class that implements the derivation, which tells a redefinition from the one it redefines</param>
        /// <param name="subject">The subject of the derivation</param>
        /// <param name="argument">The argument that, with the subject, determines the result, if any</param>
        /// <param name="derivation">The name of the derivation, supplied by the compiler</param>
        /// <returns>The <see cref="Activation"/>, reentrant when the same derivation is already being computed</returns>
        internal static Activation Enter(Type declaringType, object subject, object argument = null, [CallerMemberName] string derivation = null)
        {
            current ??= new ComputationState();

            var key = (declaringType, derivation, subject, argument);
            var isReentrant = !current.ActiveDerivations.Add(key);

            if (isReentrant)
            {
                current.ReentrantDerivationCount++;
            }

            return new Activation(key, isReentrant);
        }

        /// <summary>
        /// Computes a derivation on a new thread, for a caller that finds <see cref="HasSufficientStack"/> to be false.
        /// </summary>
        /// <typeparam name="TState">The type of the state passed to the derivation</typeparam>
        /// <typeparam name="TResult">The type of the result</typeparam>
        /// <param name="state">The state passed to the derivation</param>
        /// <param name="derivation">The derivation to compute</param>
        /// <returns>The result of the derivation</returns>
        /// <exception cref="InsufficientExecutionStackException">If the platform does not support starting a thread</exception>
        internal static TResult ContinueOnNewStack<TState, TResult>(TState state, Func<TState, TResult> derivation)
        {
            var result = default(TResult);
            ExceptionDispatchInfo failure = null;
            var callerState = current ??= new ComputationState();
            var callerScope = InheritanceScope.Current;

            try
            {
                var thread = new Thread(Continue, ContinuationStackSize) { IsBackground = true };
                thread.Start();
                thread.Join();
            }
            catch (PlatformNotSupportedException exception)
            {
                throw new InsufficientExecutionStackException("The model is nested too deeply for the available stack.", exception);
            }

            failure?.Throw();

            return result;

            void Continue()
            {
                current = callerState;
                InheritanceScope.Adopt(callerScope);

                try
                {
                    result = derivation(state);
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
            }
        }

        /// <summary>
        /// Counts a reentrant derivation met by an earlier computation whose result is reused.
        /// </summary>
        internal static void RecordReentry()
        {
            current ??= new ComputationState();
            current.ReentryCount++;
        }

        /// <summary>
        /// The derivations of one computation, whichever threads it runs on.
        /// </summary>
        private sealed class ComputationState
        {
            /// <summary>
            /// Gets the keys of the derivations being computed.
            /// </summary>
            internal HashSet<(Type DeclaringType, string Derivation, object Subject, object Argument)> ActiveDerivations { get; } = [];

            /// <summary>
            /// Gets or sets the number of reentrant derivations met.
            /// </summary>
            internal int ReentrantDerivationCount { get; set; }
        }

        /// <summary>
        /// The computation of one derivation, active until disposed.
        /// </summary>
        internal readonly struct Activation : IDisposable
        {
            /// <summary>
            /// The key of the derivation.
            /// </summary>
            private readonly (Type DeclaringType, string Derivation, object Subject, object Argument) key;

            /// <summary>
            /// Initializes a new instance of the <see cref="Activation"/> struct.
            /// </summary>
            /// <param name="key">The key of the derivation</param>
            /// <param name="isReentrant">Whether the derivation was already being computed</param>
            internal Activation((Type DeclaringType, string Derivation, object Subject, object Argument) key, bool isReentrant)
            {
                this.key = key;
                this.IsReentrant = isReentrant;
            }

            /// <summary>
            /// Gets a value indicating whether the derivation depends on its own result.
            /// </summary>
            internal bool IsReentrant { get; }

            /// <summary>
            /// Ends the computation, unless an enclosing <see cref="Activation"/> of the same derivation is still active.
            /// </summary>
            public void Dispose()
            {
                if (!this.IsReentrant)
                {
                    current.ActiveDerivations.Remove(this.key);
                }
            }
        }
    }
}
