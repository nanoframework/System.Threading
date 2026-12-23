// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Threading
{
    /// <summary>
    /// The exception that is thrown in a thread upon cancellation of an operation that the thread was executing.
    /// </summary>
    [Serializable]
    public class OperationCanceledException
        : SystemException
    {
        private CancellationToken _cancellationToken;

        /// <summary>
        /// Gets a token associated with the operation that was canceled.
        /// </summary>
        public CancellationToken CancellationToken => _cancellationToken;

        /// <summary>
        /// Initializes a new instance of the <see cref="OperationCanceledException"/> class.
        /// </summary>
        public OperationCanceledException()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="OperationCanceledException"/> class with a specified error message.
        /// </summary>
        /// <param name="message">The error message that explains the reason for the exception.</param>
        public OperationCanceledException(String message)
            : base(message)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="OperationCanceledException"/> class with a specified error message and a reference to the inner exception that is the cause of this exception.
        /// </summary>
        /// <param name="message">The error message that explains the reason for the exception.</param>
        /// <param name="innerException">The exception that is the cause of the current exception.</param>
        public OperationCanceledException(String message, Exception innerException)
            : base(message, innerException)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="OperationCanceledException"/> class with a cancellation token.
        /// </summary>
        /// <param name="token">A cancellation token associated with the operation that was canceled.</param>
        public OperationCanceledException(CancellationToken token)
        {
            _cancellationToken = token;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="OperationCanceledException"/> class with a specified error message and a cancellation token.
        /// </summary>
        /// <param name="message">The error message that explains the reason for the exception.</param>
        /// <param name="token">A cancellation token associated with the operation that was canceled.</param>
        public OperationCanceledException(String message, CancellationToken token)
            : base(message)
        {
            _cancellationToken = token;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="OperationCanceledException"/> class with a specified error message, a reference to the inner exception that is the cause of this exception, and a cancellation token.
        /// </summary>
        /// <param name="message">The error message that explains the reason for the exception.</param>
        /// <param name="innerException">The exception that is the cause of the current exception.</param>
        /// <param name="token">A cancellation token associated with the operation that was canceled.</param>
        public OperationCanceledException(String message, Exception innerException, CancellationToken token)
            : base(message, innerException)
        {
            _cancellationToken = token;
        }
    }
}
