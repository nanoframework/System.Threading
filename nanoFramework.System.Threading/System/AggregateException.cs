//
// Copyright (c) .NET Foundation and Contributors
// Portions Copyright (c) Microsoft Corporation.  All rights reserved.
// See LICENSE file in the project root for full license information.
//

using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace System
{
    /// <summary>
    /// Represents one or more errors that occur during application execution.
    /// </summary>
    public class AggregateException : Exception
    {
        private const string DefaultMessage = "One or more errors occurred.";

        private readonly ReadOnlyCollection<Exception> _innerExceptions;

        /// <summary>
        /// Initializes a new instance of the <see cref="AggregateException"/> class with a system-supplied message that describes the error.
        /// </summary>
        public AggregateException() : this(DefaultMessage, new Exception[0])
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AggregateException"/> class with a specified message that describes the error.
        /// </summary>
        /// <param name="message">The message that describes the exception.</param>
        public AggregateException(string message) : this(message, new Exception[0])
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AggregateException"/> class with a specified error message and a reference to the inner exception that is the cause of this exception.
        /// </summary>
        /// <param name="message">The message that describes the exception.</param>
        /// <param name="innerException">The exception that is the cause of the current exception.</param>
        public AggregateException(string message, Exception innerException) : this(message, new Exception[] { Validate(innerException) })
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AggregateException"/> class with references to the inner exceptions that are the cause of this exception.
        /// </summary>
        /// <param name="innerExceptions">The exceptions that are the cause of the current exception.</param>
        public AggregateException(IEnumerable<Exception> innerExceptions) : this(DefaultMessage, innerExceptions)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AggregateException"/> class with references to the inner exceptions that are the cause of this exception.
        /// </summary>
        /// <param name="innerExceptions">The exceptions that are the cause of the current exception.</param>
        public AggregateException(params Exception[] innerExceptions) : this(DefaultMessage, innerExceptions)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AggregateException"/> class with a specified error message and references to the inner exceptions that are the cause of this exception.
        /// </summary>
        /// <param name="message">The error message that explains the reason for the exception.</param>
        /// <param name="innerExceptions">The exceptions that are the cause of the current exception.</param>
        public AggregateException(string message, IEnumerable<Exception> innerExceptions)
            : this(message, Copy(innerExceptions))
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AggregateException"/> class with a specified error message and references to the inner exceptions that are the cause of this exception.
        /// </summary>
        /// <param name="message">The error message that explains the reason for the exception.</param>
        /// <param name="innerExceptions">The exceptions that are the cause of the current exception.</param>
        public AggregateException(string message, params Exception[] innerExceptions)
            : base(message, innerExceptions != null && innerExceptions.Length > 0 ? innerExceptions[0] : null)
        {
            if (innerExceptions == null)
            {
                throw new ArgumentNullException();
            }

            Exception[] copy = new Exception[innerExceptions.Length];

            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = Validate(innerExceptions[i]);
            }

            _innerExceptions = new ReadOnlyCollection<Exception>(copy);
        }

        /// <summary>
        /// Gets a read-only collection of the <see cref="Exception"/> instances that caused the current exception.
        /// </summary>
        public ReadOnlyCollection<Exception> InnerExceptions => _innerExceptions;

        internal Exception[] CopyInnerExceptions()
        {
            Exception[] copy = new Exception[_innerExceptions.Count];
            _innerExceptions.CopyTo(copy, 0);

            return copy;
        }

        /// <summary>
        /// Gets a message that describes the exception.
        /// </summary>
        public override string Message
        {
            get
            {
                if (_innerExceptions.Count == 0)
                {
                    return base.Message;
                }

                string message = base.Message;

                for (int i = 0; i < _innerExceptions.Count; i++)
                {
                    message += (i == 0 ? " (" : " (") + _innerExceptions[i].Message + ")";
                }

                return message;
            }
        }

        /// <summary>
        /// Returns the <see cref="AggregateException"/> that is the root cause of this exception.
        /// </summary>
        /// <returns>The first inner exception that is not an <see cref="AggregateException"/> with a single inner exception, or this exception.</returns>
        public Exception GetBaseException()
        {
            Exception back = this;
            AggregateException backAsAggregate = this;

            while (backAsAggregate != null && backAsAggregate.InnerExceptions.Count == 1)
            {
                back = back.InnerException;
                backAsAggregate = back as AggregateException;
            }

            return back;
        }

        /// <summary>
        /// Flattens an <see cref="AggregateException"/> instances into a single, new instance.
        /// </summary>
        /// <returns>A new, flattened <see cref="AggregateException"/>.</returns>
        public AggregateException Flatten()
        {
            Exception[] items = new Exception[4];
            int count = 0;

            AggregateException[] pending = new AggregateException[4];
            int pendingCount = 0;
            pending[pendingCount++] = this;

            for (int p = 0; p < pendingCount; p++)
            {
                ReadOnlyCollection<Exception> inner = pending[p].InnerExceptions;

                for (int i = 0; i < inner.Count; i++)
                {
                    AggregateException nested = inner[i] as AggregateException;

                    if (nested != null)
                    {
                        if (pendingCount == pending.Length)
                        {
                            AggregateException[] larger = new AggregateException[pendingCount * 2];
                            Array.Copy(pending, larger, pendingCount);
                            pending = larger;
                        }

                        pending[pendingCount++] = nested;
                    }
                    else
                    {
                        if (count == items.Length)
                        {
                            Exception[] larger = new Exception[count * 2];
                            Array.Copy(items, larger, count);
                            items = larger;
                        }

                        items[count++] = inner[i];
                    }
                }
            }

            Exception[] flattened = new Exception[count];
            Array.Copy(items, flattened, count);

            return new AggregateException(base.Message, flattened);
        }

        /// <summary>
        /// Invokes a handler on each <see cref="Exception"/> contained by this <see cref="AggregateException"/>.
        /// </summary>
        /// <param name="predicate">The predicate to execute for each exception. It returns <see langword="true"/> to indicate the exception was handled.</param>
        public void Handle(Func<Exception, bool> predicate)
        {
            if (predicate == null)
            {
                throw new ArgumentNullException();
            }

            Exception[] unhandled = new Exception[_innerExceptions.Count];
            int count = 0;

            for (int i = 0; i < _innerExceptions.Count; i++)
            {
                if (!predicate(_innerExceptions[i]))
                {
                    unhandled[count++] = _innerExceptions[i];
                }
            }

            if (count > 0)
            {
                Exception[] result = new Exception[count];
                Array.Copy(unhandled, result, count);

                throw new AggregateException(base.Message, result);
            }
        }

        private static Exception Validate(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentException();
            }

            return exception;
        }

        private static Exception[] Copy(IEnumerable<Exception> source)
        {
            if (source == null)
            {
                throw new ArgumentNullException();
            }

            Exception[] array = source as Exception[];

            if (array != null)
            {
                return array;
            }

            Exception[] items = new Exception[4];
            int count = 0;

            IEnumerator<Exception> enumerator = source.GetEnumerator();

            try
            {
                while (enumerator.MoveNext())
                {
                    if (count == items.Length)
                    {
                        Exception[] larger = new Exception[count * 2];
                        Array.Copy(items, larger, count);
                        items = larger;
                    }

                    items[count++] = enumerator.Current;
                }
            }
            finally
            {
                enumerator.Dispose();
            }

            Exception[] result = new Exception[count];
            Array.Copy(items, result, count);

            return result;
        }
    }
}
