//
// Copyright (c) .NET Foundation and Contributors
// Portions Copyright (c) Microsoft Corporation.  All rights reserved.
// See LICENSE file in the project root for full license information.
//

using System.Runtime.CompilerServices;

namespace System.Threading.Tasks
{
    /// <summary>
    /// Represents an asynchronous operation that can return a value.
    /// </summary>
    /// <typeparam name="TResult">The type of the result produced by this <see cref="Task{TResult}"/>.</typeparam>
    public class Task<TResult> : Task
    {
        internal TResult _result;

        internal Task()
        {
        }

        internal Task(TResult result, bool completed) : base(StateRanToCompletion)
        {
            _result = result;
        }

        /// <summary>
        /// Initializes a new <see cref="Task{TResult}"/> with the specified function.
        /// </summary>
        /// <param name="function">The delegate that represents the code to execute in the task. When the function has completed, the task's <see cref="Result"/> property will be set to return the result value of the function.</param>
        public Task(Func<TResult> function) : this(function, default)
        {
        }

        /// <summary>
        /// Initializes a new <see cref="Task{TResult}"/> with the specified function and <see cref="CancellationToken"/>.
        /// </summary>
        /// <param name="function">The delegate that represents the code to execute in the task.</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/> to be assigned to this task.</param>
        public Task(Func<TResult> function, CancellationToken cancellationToken)
        {
            if (function == null)
            {
                throw new ArgumentNullException();
            }

            InitializeBody(function, cancellationToken);
        }

        /// <summary>
        /// Gets the result value of this <see cref="Task{TResult}"/>.
        /// </summary>
        /// <value>
        /// The result value of this <see cref="Task{TResult}"/>, which is of the same type as the task's type parameter.
        /// </value>
        public TResult Result
        {
            get
            {
                InternalWait(Timeout.Infinite);
                ThrowIfExceptional(true);

                return _result;
            }
        }

        internal override void InnerInvoke(object action)
        {
            _result = ((Func<TResult>)action)();
        }

        internal bool TrySetResult(TResult result)
        {
            if (!TryClaim())
            {
                return false;
            }

            _result = result;
            FinishSuccessfully();

            return true;
        }

        internal override bool TrySetResultFrom(Task completed)
        {
            Task<TResult> typed = completed as Task<TResult>;

            return TrySetResult(typed != null ? typed._result : default);
        }

        internal override object GetResultObject()
        {
            return _result;
        }

        internal TResult GetResultAfterValidate()
        {
            ValidateEnd();

            return _result;
        }

        /// <summary>
        /// Gets an awaiter used to await this <see cref="Task{TResult}"/>.
        /// </summary>
        /// <returns>An awaiter instance.</returns>
        public new TaskAwaiter<TResult> GetAwaiter()
        {
            return new TaskAwaiter<TResult>(this);
        }

        /// <summary>
        /// Configures an awaiter used to await this <see cref="Task{TResult}"/>.
        /// </summary>
        /// <param name="continueOnCapturedContext"><see langword="true"/> to attempt to marshal the continuation back to the original context captured; otherwise <see langword="false"/>.</param>
        /// <returns>An object used to await this task.</returns>
        public new ConfiguredTaskAwaitable<TResult> ConfigureAwait(bool continueOnCapturedContext)
        {
            return new ConfiguredTaskAwaitable<TResult>(this, continueOnCapturedContext);
        }

        /// <summary>
        /// Creates a continuation that executes when the target task completes.
        /// </summary>
        /// <param name="continuationAction">An action to run when the task completes. When run, the delegate is passed the completed task as an argument.</param>
        /// <returns>A new continuation task.</returns>
        public Task ContinueWith(Action<Task<TResult>> continuationAction)
        {
            if (continuationAction == null)
            {
                throw new ArgumentNullException();
            }

            return ContinueWithCore<VoidTaskResult>(t =>
            {
                continuationAction((Task<TResult>)t);
                return default(VoidTaskResult);
            });
        }

        /// <summary>
        /// Creates a continuation that executes when the target task completes.
        /// </summary>
        /// <typeparam name="TNewResult">The type of the result produced by the continuation.</typeparam>
        /// <param name="continuationFunction">A function to run when the task completes. When run, the delegate is passed the completed task as an argument.</param>
        /// <returns>A new continuation task.</returns>
        public Task<TNewResult> ContinueWith<TNewResult>(Func<Task<TResult>, TNewResult> continuationFunction)
        {
            if (continuationFunction == null)
            {
                throw new ArgumentNullException();
            }

            return ContinueWithCore<TNewResult>(t => continuationFunction((Task<TResult>)t));
        }
    }
}
