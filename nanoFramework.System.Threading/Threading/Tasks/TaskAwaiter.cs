//
// Copyright (c) .NET Foundation and Contributors
// Portions Copyright (c) Microsoft Corporation.  All rights reserved.
// See LICENSE file in the project root for full license information.
//

using System.Runtime.CompilerServices;

namespace System.Threading.Tasks
{
    /// <summary>
    /// Provides an object that waits for the completion of an asynchronous task.
    /// This type is intended for compiler use only.
    /// </summary>
    public readonly struct TaskAwaiter : ICriticalNotifyCompletion
    {
        private readonly Task _task;

        internal TaskAwaiter(Task task)
        {
            _task = task;
        }

        /// <summary>
        /// Gets a value that indicates whether the asynchronous task has completed.
        /// </summary>
        public bool IsCompleted => _task.IsCompleted;

        /// <summary>
        /// Ends the wait for the completion of the asynchronous task.
        /// </summary>
        public void GetResult()
        {
            _task.ValidateEnd();
        }

        /// <summary>
        /// Sets the action to perform when the awaiter stops waiting for the asynchronous task to complete.
        /// </summary>
        /// <param name="continuation">The action to perform when the wait operation completes.</param>
        public void OnCompleted(Action continuation)
        {
            _task.AwaitOnCompleted(continuation, true);
        }

        /// <summary>
        /// Schedules the continuation action for the asynchronous task associated with this awaiter.
        /// </summary>
        /// <param name="continuation">The action to invoke when the await operation completes.</param>
        public void UnsafeOnCompleted(Action continuation)
        {
            _task.AwaitOnCompleted(continuation, true);
        }
    }

    /// <summary>
    /// Represents an object that waits for the completion of an asynchronous task and provides a parameter for the result.
    /// This type is intended for compiler use only.
    /// </summary>
    /// <typeparam name="TResult">The result for the task.</typeparam>
    public readonly struct TaskAwaiter<TResult> : ICriticalNotifyCompletion
    {
        private readonly Task<TResult> _task;

        internal TaskAwaiter(Task<TResult> task)
        {
            _task = task;
        }

        /// <summary>
        /// Gets a value that indicates whether the asynchronous task has completed.
        /// </summary>
        public bool IsCompleted => _task.IsCompleted;

        /// <summary>
        /// Ends the wait for the completion of the asynchronous task.
        /// </summary>
        /// <returns>The result of the completed task.</returns>
        public TResult GetResult()
        {
            return _task.GetResultAfterValidate();
        }

        /// <summary>
        /// Sets the action to perform when the awaiter stops waiting for the asynchronous task to complete.
        /// </summary>
        /// <param name="continuation">The action to perform when the wait operation completes.</param>
        public void OnCompleted(Action continuation)
        {
            _task.AwaitOnCompleted(continuation, true);
        }

        /// <summary>
        /// Schedules the continuation action for the asynchronous task associated with this awaiter.
        /// </summary>
        /// <param name="continuation">The action to invoke when the await operation completes.</param>
        public void UnsafeOnCompleted(Action continuation)
        {
            _task.AwaitOnCompleted(continuation, true);
        }
    }
}
