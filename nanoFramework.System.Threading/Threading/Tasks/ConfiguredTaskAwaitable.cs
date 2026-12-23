//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

using System.Runtime.CompilerServices;

namespace System.Threading.Tasks
{
    /// <summary>
    /// Provides an awaitable object that allows for configured awaits on <see cref="Task"/>.
    /// This type is intended for compiler use only.
    /// </summary>
    public readonly struct ConfiguredTaskAwaitable
    {
        private readonly ConfiguredTaskAwaiter _awaiter;

        internal ConfiguredTaskAwaitable(Task task, bool continueOnCapturedContext)
        {
            _awaiter = new ConfiguredTaskAwaiter(task, continueOnCapturedContext);
        }

        /// <summary>
        /// Gets an awaiter for this awaitable.
        /// </summary>
        /// <returns>The awaiter.</returns>
        public ConfiguredTaskAwaiter GetAwaiter()
        {
            return _awaiter;
        }

        /// <summary>
        /// Provides an awaiter for a <see cref="ConfiguredTaskAwaitable"/>.
        /// This type is intended for compiler use only.
        /// </summary>
        public readonly struct ConfiguredTaskAwaiter : ICriticalNotifyCompletion
        {
            private readonly Task _task;
            private readonly bool _continueOnCapturedContext;

            internal ConfiguredTaskAwaiter(Task task, bool continueOnCapturedContext)
            {
                _task = task;
                _continueOnCapturedContext = continueOnCapturedContext;
            }

            /// <summary>
            /// Gets whether the task being awaited is completed.
            /// </summary>
            public bool IsCompleted => _task.IsCompleted;

            /// <summary>
            /// Schedules the continuation onto the task associated with this awaiter.
            /// </summary>
            /// <param name="continuation">The action to invoke when the await operation completes.</param>
            public void OnCompleted(Action continuation)
            {
                _task.AwaitOnCompleted(continuation, _continueOnCapturedContext);
            }

            /// <summary>
            /// Schedules the continuation onto the task associated with this awaiter.
            /// </summary>
            /// <param name="continuation">The action to invoke when the await operation completes.</param>
            public void UnsafeOnCompleted(Action continuation)
            {
                _task.AwaitOnCompleted(continuation, _continueOnCapturedContext);
            }

            /// <summary>
            /// Ends the await on the completed task.
            /// </summary>
            public void GetResult()
            {
                _task.ValidateEnd();
            }
        }
    }

    /// <summary>
    /// Provides an awaitable object that allows for configured awaits on <see cref="Task{TResult}"/>.
    /// This type is intended for compiler use only.
    /// </summary>
    /// <typeparam name="TResult">The type of the result produced by the task.</typeparam>
    public readonly struct ConfiguredTaskAwaitable<TResult>
    {
        private readonly ConfiguredTaskAwaiter _awaiter;

        internal ConfiguredTaskAwaitable(Task<TResult> task, bool continueOnCapturedContext)
        {
            _awaiter = new ConfiguredTaskAwaiter(task, continueOnCapturedContext);
        }

        /// <summary>
        /// Gets an awaiter for this awaitable.
        /// </summary>
        /// <returns>The awaiter.</returns>
        public ConfiguredTaskAwaiter GetAwaiter()
        {
            return _awaiter;
        }

        /// <summary>
        /// Provides an awaiter for a <see cref="ConfiguredTaskAwaitable{TResult}"/>.
        /// This type is intended for compiler use only.
        /// </summary>
        public readonly struct ConfiguredTaskAwaiter : ICriticalNotifyCompletion
        {
            private readonly Task<TResult> _task;
            private readonly bool _continueOnCapturedContext;

            internal ConfiguredTaskAwaiter(Task<TResult> task, bool continueOnCapturedContext)
            {
                _task = task;
                _continueOnCapturedContext = continueOnCapturedContext;
            }

            /// <summary>
            /// Gets whether the task being awaited is completed.
            /// </summary>
            public bool IsCompleted => _task.IsCompleted;

            /// <summary>
            /// Schedules the continuation onto the task associated with this awaiter.
            /// </summary>
            /// <param name="continuation">The action to invoke when the await operation completes.</param>
            public void OnCompleted(Action continuation)
            {
                _task.AwaitOnCompleted(continuation, _continueOnCapturedContext);
            }

            /// <summary>
            /// Schedules the continuation onto the task associated with this awaiter.
            /// </summary>
            /// <param name="continuation">The action to invoke when the await operation completes.</param>
            public void UnsafeOnCompleted(Action continuation)
            {
                _task.AwaitOnCompleted(continuation, _continueOnCapturedContext);
            }

            /// <summary>
            /// Ends the await on the completed task.
            /// </summary>
            /// <returns>The result of the completed task.</returns>
            public TResult GetResult()
            {
                return _task.GetResultAfterValidate();
            }
        }
    }

    /// <summary>
    /// Provides an awaitable context for switching into a target environment.
    /// This type is intended for compiler use only.
    /// </summary>
    public readonly struct YieldAwaitable
    {
        /// <summary>
        /// Gets an awaiter for this <see cref="YieldAwaitable"/>.
        /// </summary>
        /// <returns>An awaiter instance.</returns>
        public YieldAwaiter GetAwaiter()
        {
            return default;
        }

        /// <summary>
        /// Provides an awaiter that switches into a target environment.
        /// This type is intended for compiler use only.
        /// </summary>
        public readonly struct YieldAwaiter : ICriticalNotifyCompletion
        {
            private static readonly WaitCallback s_runOnPool = RunAction;
            private static readonly SendOrPostCallback s_runOnContext = RunAction;

            /// <summary>
            /// Gets whether a yield is not required. Always <see langword="false"/>.
            /// </summary>
            public bool IsCompleted => false;

            /// <summary>
            /// Posts the continuation back to the current context, or to the thread pool when there is none.
            /// </summary>
            /// <param name="continuation">The action to invoke asynchronously.</param>
            public void OnCompleted(Action continuation)
            {
                QueueContinuation(continuation);
            }

            /// <summary>
            /// Posts the continuation back to the current context, or to the thread pool when there is none.
            /// </summary>
            /// <param name="continuation">The action to invoke asynchronously.</param>
            public void UnsafeOnCompleted(Action continuation)
            {
                QueueContinuation(continuation);
            }

            /// <summary>
            /// Ends the await operation.
            /// </summary>
            public void GetResult()
            {
            }

            private static void QueueContinuation(Action continuation)
            {
                if (continuation == null)
                {
                    throw new ArgumentNullException();
                }

                SynchronizationContext context = SynchronizationContext.Current;

                if (context != null && !ReferenceEquals(context.GetType(), typeof(SynchronizationContext)))
                {
                    context.Post(s_runOnContext, continuation);
                }
                else
                {
                    ThreadPool.Enqueue(s_runOnPool, continuation);
                }
            }

            private static void RunAction(object state)
            {
                ((Action)state)();
            }
        }
    }
}
