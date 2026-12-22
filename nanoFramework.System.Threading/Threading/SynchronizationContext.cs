//
// Copyright (c) .NET Foundation and Contributors
// Portions Copyright (c) Microsoft Corporation.  All rights reserved.
// See LICENSE file in the project root for full license information.
//

namespace System.Threading
{
    /// <summary>
    /// Provides the basic functionality for propagating a synchronization context in various synchronization models.
    /// </summary>
    public class SynchronizationContext
    {
        private static readonly WaitCallback s_postCallback = RunPosted;

        private bool _waitNotificationRequired;

        /// <summary>
        /// Creates a new instance of the <see cref="SynchronizationContext"/> class.
        /// </summary>
        public SynchronizationContext()
        {
        }

        /// <summary>
        /// Gets the synchronization context for the current thread.
        /// </summary>
        /// <value>
        /// The synchronization context of the current thread, or <see langword="null"/> if none was set.
        /// </value>
        public static SynchronizationContext Current => (SynchronizationContext)Thread.ThreadSlot;

        /// <summary>
        /// Sets the current synchronization context.
        /// </summary>
        /// <param name="syncContext">The <see cref="SynchronizationContext"/> object to be set.</param>
        public static void SetSynchronizationContext(SynchronizationContext syncContext)
        {
            Thread.ThreadSlot = syncContext;
        }

        /// <summary>
        /// Creates a copy of the synchronization context.
        /// </summary>
        /// <returns>A new <see cref="SynchronizationContext"/> object.</returns>
        public virtual SynchronizationContext CreateCopy()
        {
            return new SynchronizationContext();
        }

        /// <summary>
        /// Determines if wait notification is required.
        /// </summary>
        /// <returns><see langword="true"/> if wait notification is required; otherwise, <see langword="false"/>.</returns>
        public bool IsWaitNotificationRequired()
        {
            return _waitNotificationRequired;
        }

        /// <summary>
        /// Sets notification that operation is complete.
        /// </summary>
        public virtual void OperationCompleted()
        {
        }

        /// <summary>
        /// Sets notification that operation is about to start.
        /// </summary>
        public virtual void OperationStarted()
        {
        }

        /// <summary>
        /// Dispatches an asynchronous message to a synchronization context.
        /// </summary>
        /// <param name="d">The <see cref="SendOrPostCallback"/> delegate to call.</param>
        /// <param name="state">The object passed to the delegate.</param>
        public virtual void Post(SendOrPostCallback d, object state)
        {
            ThreadPool.Enqueue(s_postCallback, new PostedWork(d, state));
        }

        /// <summary>
        /// Dispatches a synchronous message to a synchronization context.
        /// </summary>
        /// <param name="d">The <see cref="SendOrPostCallback"/> delegate to call.</param>
        /// <param name="state">The object passed to the delegate.</param>
        public virtual void Send(SendOrPostCallback d, object state)
        {
            d(state);
        }

        /// <summary>
        /// Sets notification that wait notification is required and prepares the callback method so it can be called more reliably when a wait occurs.
        /// </summary>
        protected void SetWaitNotificationRequired()
        {
            _waitNotificationRequired = true;
        }

        private static void RunPosted(object state)
        {
            PostedWork work = (PostedWork)state;
            work.Callback(work.State);
        }

        private sealed class PostedWork
        {
            internal readonly SendOrPostCallback Callback;
            internal readonly object State;

            internal PostedWork(SendOrPostCallback callback, object state)
            {
                Callback = callback;
                State = state;
            }
        }
    }
}
