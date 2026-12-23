//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

namespace System.Threading.Tasks
{
    /// <summary>
    /// Represents an exception used to communicate task cancellation.
    /// </summary>
    public class TaskCanceledException : OperationCanceledException
    {
        private readonly Task _task;

        /// <summary>
        /// Initializes a new instance of the <see cref="TaskCanceledException"/> class.
        /// </summary>
        public TaskCanceledException() : base("A task was canceled.")
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="TaskCanceledException"/> class with a specified error message.
        /// </summary>
        /// <param name="message">The message that describes the error.</param>
        public TaskCanceledException(string message) : base(message)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="TaskCanceledException"/> class with a specified error message and a reference to the inner exception that is the cause of this exception.
        /// </summary>
        /// <param name="message">The error message that explains the reason for the exception.</param>
        /// <param name="innerException">The exception that is the cause of the current exception.</param>
        public TaskCanceledException(string message, Exception innerException) : base(message, innerException)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="TaskCanceledException"/> class with a reference to the <see cref="Task"/> that has been canceled.
        /// </summary>
        /// <param name="task">A task that has been canceled.</param>
        public TaskCanceledException(Task task) : base("A task was canceled.", task == null ? default : task.GetCancellationToken())
        {
            _task = task;
        }

        internal TaskCanceledException(Task task, CancellationToken cancellationToken) : base("A task was canceled.", cancellationToken)
        {
            _task = task;
        }

        /// <summary>
        /// Gets the task associated with this exception.
        /// </summary>
        public Task Task => _task;
    }
}
