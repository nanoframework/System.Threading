//
// Copyright (c) .NET Foundation and Contributors
// Portions Copyright (c) Microsoft Corporation.  All rights reserved.
// See LICENSE file in the project root for full license information.
//

using System.Collections.Generic;

namespace System.Threading.Tasks
{
    /// <summary>
    /// Represents the producer side of a <see cref="Task{TResult}"/> unbound to a delegate, providing access to the consumer side through the <see cref="Task"/> property.
    /// </summary>
    /// <typeparam name="TResult">The type of the result value associated with this <see cref="TaskCompletionSource{TResult}"/>.</typeparam>
    public class TaskCompletionSource<TResult>
    {
        private readonly Task<TResult> _task = new Task<TResult>();

        /// <summary>
        /// Gets the <see cref="Task{TResult}"/> created by this <see cref="TaskCompletionSource{TResult}"/>.
        /// </summary>
        public Task<TResult> Task => _task;

        /// <summary>
        /// Transitions the underlying <see cref="Task{TResult}"/> into the RanToCompletion state.
        /// </summary>
        /// <param name="result">The result value to bind to this <see cref="Task{TResult}"/>.</param>
        public void SetResult(TResult result)
        {
            if (!TrySetResult(result))
            {
                throw new InvalidOperationException();
            }
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task{TResult}"/> into the RanToCompletion state.
        /// </summary>
        /// <param name="result">The result value to bind to this <see cref="Task{TResult}"/>.</param>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetResult(TResult result)
        {
            return _task.TrySetResult(result);
        }

        /// <summary>
        /// Transitions the underlying <see cref="Task{TResult}"/> into the Faulted state.
        /// </summary>
        /// <param name="exception">The exception to bind to this <see cref="Task{TResult}"/>.</param>
        public void SetException(Exception exception)
        {
            if (!TrySetException(exception))
            {
                throw new InvalidOperationException();
            }
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task{TResult}"/> into the Faulted state.
        /// </summary>
        /// <param name="exception">The exception to bind to this <see cref="Task{TResult}"/>.</param>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetException(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }

            return _task.TrySetFaulted(new Exception[] { exception });
        }

        /// <summary>
        /// Transitions the underlying <see cref="Task{TResult}"/> into the Faulted state.
        /// </summary>
        /// <param name="exceptions">The collection of exceptions to bind to this <see cref="Task{TResult}"/>.</param>
        public void SetException(IEnumerable<Exception> exceptions)
        {
            if (!TrySetException(exceptions))
            {
                throw new InvalidOperationException();
            }
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task{TResult}"/> into the Faulted state.
        /// </summary>
        /// <param name="exceptions">The collection of exceptions to bind to this <see cref="Task{TResult}"/>.</param>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetException(IEnumerable<Exception> exceptions)
        {
            if (exceptions == null)
            {
                throw new ArgumentNullException();
            }

            Exception[] errors = new AggregateException(exceptions).CopyInnerExceptions();

            if (errors.Length == 0)
            {
                throw new ArgumentException();
            }

            return _task.TrySetFaulted(errors);
        }

        /// <summary>
        /// Transitions the underlying <see cref="Task{TResult}"/> into the Canceled state.
        /// </summary>
        public void SetCanceled()
        {
            if (!TrySetCanceled())
            {
                throw new InvalidOperationException();
            }
        }

        /// <summary>
        /// Transitions the underlying <see cref="Task{TResult}"/> into the Canceled state.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token with which to cancel the task.</param>
        public void SetCanceled(CancellationToken cancellationToken)
        {
            if (!TrySetCanceled(cancellationToken))
            {
                throw new InvalidOperationException();
            }
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task{TResult}"/> into the Canceled state.
        /// </summary>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetCanceled()
        {
            return _task.TrySetCanceledCore(null);
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task{TResult}"/> into the Canceled state.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token with which to cancel the task.</param>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetCanceled(CancellationToken cancellationToken)
        {
            return _task.TrySetCanceledCore(new TaskCanceledException(_task, cancellationToken));
        }
    }

    /// <summary>
    /// Represents the producer side of a <see cref="Task"/> unbound to a delegate, providing access to the consumer side through the <see cref="Task"/> property.
    /// </summary>
    public class TaskCompletionSource
    {
        private readonly TaskCompletionSource<VoidTaskResult> _source = new TaskCompletionSource<VoidTaskResult>();

        /// <summary>
        /// Gets the <see cref="Task"/> created by this <see cref="TaskCompletionSource"/>.
        /// </summary>
        public Task Task => _source.Task;

        /// <summary>
        /// Transitions the underlying <see cref="Task"/> into the RanToCompletion state.
        /// </summary>
        public void SetResult()
        {
            _source.SetResult(default);
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task"/> into the RanToCompletion state.
        /// </summary>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetResult()
        {
            return _source.TrySetResult(default);
        }

        /// <summary>
        /// Transitions the underlying <see cref="Task"/> into the Faulted state.
        /// </summary>
        /// <param name="exception">The exception to bind to this <see cref="Task"/>.</param>
        public void SetException(Exception exception)
        {
            _source.SetException(exception);
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task"/> into the Faulted state.
        /// </summary>
        /// <param name="exception">The exception to bind to this <see cref="Task"/>.</param>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetException(Exception exception)
        {
            return _source.TrySetException(exception);
        }

        /// <summary>
        /// Transitions the underlying <see cref="Task"/> into the Faulted state.
        /// </summary>
        /// <param name="exceptions">The collection of exceptions to bind to this <see cref="Task"/>.</param>
        public void SetException(IEnumerable<Exception> exceptions)
        {
            _source.SetException(exceptions);
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task"/> into the Faulted state.
        /// </summary>
        /// <param name="exceptions">The collection of exceptions to bind to this <see cref="Task"/>.</param>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetException(IEnumerable<Exception> exceptions)
        {
            return _source.TrySetException(exceptions);
        }

        /// <summary>
        /// Transitions the underlying <see cref="Task"/> into the Canceled state.
        /// </summary>
        public void SetCanceled()
        {
            _source.SetCanceled();
        }

        /// <summary>
        /// Transitions the underlying <see cref="Task"/> into the Canceled state.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token with which to cancel the task.</param>
        public void SetCanceled(CancellationToken cancellationToken)
        {
            _source.SetCanceled(cancellationToken);
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task"/> into the Canceled state.
        /// </summary>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetCanceled()
        {
            return _source.TrySetCanceled();
        }

        /// <summary>
        /// Attempts to transition the underlying <see cref="Task"/> into the Canceled state.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token with which to cancel the task.</param>
        /// <returns><see langword="true"/> if the operation was successful; otherwise <see langword="false"/>.</returns>
        public bool TrySetCanceled(CancellationToken cancellationToken)
        {
            return _source.TrySetCanceled(cancellationToken);
        }
    }
}
