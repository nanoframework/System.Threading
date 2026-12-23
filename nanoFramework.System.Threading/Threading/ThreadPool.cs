//
// Copyright (c) .NET Foundation and Contributors
// Portions Copyright (c) Microsoft Corporation.  All rights reserved.
// See LICENSE file in the project root for full license information.
//

namespace System.Threading
{
    /// <summary>
    /// Provides a pool of threads that can be used to execute tasks, post work items, and process asynchronous I/O.
    /// </summary>
    public static class ThreadPool
    {
        private static readonly object s_limitsLock = new object();
        private static int s_minThreads;

        /// <summary>
        /// Gets the number of thread pool threads that currently exist.
        /// </summary>
        public static int ThreadCount => ThreadPoolDispatcher.ThreadCount;

        /// <summary>
        /// Gets the number of work items that have been processed so far.
        /// </summary>
        public static long CompletedWorkItemCount => ThreadPoolDispatcher.CompletedWorkItemCount;

        /// <summary>
        /// Gets the number of work items that are currently queued to be processed.
        /// </summary>
        public static long PendingWorkItemCount => ThreadPoolDispatcher.PendingWorkItemCount;

        /// <summary>
        /// Queues a method for execution. The method executes when a thread pool thread becomes available.
        /// </summary>
        /// <param name="callBack">A <see cref="WaitCallback"/> that represents the method to be executed.</param>
        /// <remarks>
        /// The method never returns <see langword="false"/>. When no thread can be started to run the item, the call throws <see cref="OutOfMemoryException"/> and the item is not queued.
        /// </remarks>
        /// <returns><see langword="true"/> if the method is successfully queued.</returns>
        public static bool QueueUserWorkItem(WaitCallback callBack)
        {
            return QueueUserWorkItem(callBack, null);
        }

        /// <summary>
        /// Queues a method for execution, and specifies an object containing data to be used by the method.
        /// </summary>
        /// <param name="callBack">A <see cref="WaitCallback"/> that represents the method to be executed.</param>
        /// <param name="state">An object containing data to be used by the method.</param>
        /// <remarks>
        /// The method never returns <see langword="false"/>. When no thread can be started to run the item, the call throws <see cref="OutOfMemoryException"/> and the item is not queued.
        /// </remarks>
        /// <returns><see langword="true"/> if the method is successfully queued.</returns>
        public static bool QueueUserWorkItem(WaitCallback callBack, object state)
        {
            if (callBack == null)
            {
                throw new ArgumentNullException();
            }

            Enqueue(callBack, state);

            return true;
        }

        /// <summary>
        /// Queues a method specified by an <see cref="Action{T}"/> delegate for execution, and provides data that the method uses.
        /// </summary>
        /// <typeparam name="TState">The type of elements of <paramref name="state"/>.</typeparam>
        /// <param name="callBack">An <see cref="Action{T}"/> representing the method to execute.</param>
        /// <param name="state">An object containing data to be used by the method.</param>
        /// <param name="preferLocal">A hint to prefer a queue close to the current thread. There are no per-thread queues, so it has no effect.</param>
        /// <returns><see langword="true"/> if the method is successfully queued.</returns>
        public static bool QueueUserWorkItem<TState>(Action<TState> callBack, TState state, bool preferLocal)
        {
            if (callBack == null)
            {
                throw new ArgumentNullException();
            }

            Enqueue(new StateWorkItem<TState>(callBack, state).Run, null);

            return true;
        }

        /// <summary>
        /// Queues the specified delegate to the thread pool. Execution context is not flowed, as there is none.
        /// </summary>
        /// <param name="callBack">A <see cref="WaitCallback"/> that represents the delegate to invoke when a thread in the thread pool picks up the work item.</param>
        /// <param name="state">The object that is passed to the delegate when serviced from the thread pool.</param>
        /// <returns><see langword="true"/> if the method is successfully queued.</returns>
        public static bool UnsafeQueueUserWorkItem(WaitCallback callBack, object state)
        {
            return QueueUserWorkItem(callBack, state);
        }

        /// <summary>
        /// Retrieves the difference between the maximum number of thread pool threads returned by <see cref="GetMaxThreads"/>, and the number currently active.
        /// </summary>
        /// <param name="workerThreads">The number of available worker threads.</param>
        /// <param name="completionPortThreads">Always 0, there are no completion port threads.</param>
        public static void GetAvailableThreads(out int workerThreads, out int completionPortThreads)
        {
            int available = ThreadPoolDispatcher.MaxThreads - ThreadPoolDispatcher.BusyThreadCount;

            workerThreads = available > 0 ? available : 0;
            completionPortThreads = 0;
        }

        /// <summary>
        /// Retrieves the number of requests to the thread pool that can be active concurrently.
        /// </summary>
        /// <param name="workerThreads">The maximum number of worker threads in the thread pool.</param>
        /// <param name="completionPortThreads">Always 0, there are no completion port threads.</param>
        public static void GetMaxThreads(out int workerThreads, out int completionPortThreads)
        {
            workerThreads = ThreadPoolDispatcher.MaxThreads;
            completionPortThreads = 0;
        }

        /// <summary>
        /// Sets the number of requests to the thread pool that can be active concurrently.
        /// </summary>
        /// <param name="workerThreads">The maximum number of worker threads in the thread pool.</param>
        /// <param name="completionPortThreads">Must be 0, there are no completion port threads.</param>
        /// <returns><see langword="true"/> if the change is successful; otherwise, <see langword="false"/>.</returns>
        public static bool SetMaxThreads(int workerThreads, int completionPortThreads)
        {
            lock (s_limitsLock)
            {
                if (workerThreads < 1 || workerThreads < s_minThreads || completionPortThreads != 0)
                {
                    return false;
                }

                return ThreadPoolDispatcher.TrySetMaxThreads(workerThreads);
            }
        }

        /// <summary>
        /// Retrieves the minimum number of threads the thread pool creates on demand.
        /// </summary>
        /// <param name="workerThreads">The minimum number of worker threads.</param>
        /// <param name="completionPortThreads">Always 0, there are no completion port threads.</param>
        public static void GetMinThreads(out int workerThreads, out int completionPortThreads)
        {
            lock (s_limitsLock)
            {
                workerThreads = s_minThreads;
            }

            completionPortThreads = 0;
        }

        /// <summary>
        /// Sets the minimum number of threads the thread pool creates on demand.
        /// </summary>
        /// <remarks>
        /// The pool starts a thread for each work item up to the maximum, with no throttling delay, so the value is only recorded and kept consistent with the maximum.
        /// </remarks>
        /// <param name="workerThreads">The minimum number of worker threads.</param>
        /// <param name="completionPortThreads">Must be 0, there are no completion port threads.</param>
        /// <returns><see langword="true"/> if the change is successful; otherwise, <see langword="false"/>.</returns>
        public static bool SetMinThreads(int workerThreads, int completionPortThreads)
        {
            lock (s_limitsLock)
            {
                if (workerThreads < 0 || workerThreads > ThreadPoolDispatcher.MaxThreads || completionPortThreads != 0)
                {
                    return false;
                }

                s_minThreads = workerThreads;

                return true;
            }
        }

        internal static void Enqueue(WaitCallback callback, object state)
        {
            ThreadPoolDispatcher.Enqueue(callback, state);
        }

        private sealed class StateWorkItem<TState>
        {
            private readonly Action<TState> _callback;
            private readonly TState _state;

            internal StateWorkItem(Action<TState> callback, TState state)
            {
                _callback = callback;
                _state = state;
            }

            internal void Run(object unused)
            {
                _callback(_state);
            }
        }
    }
}
