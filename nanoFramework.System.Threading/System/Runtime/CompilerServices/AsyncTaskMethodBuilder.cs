//
// Copyright (c) .NET Foundation and Contributors
// Portions Copyright (c) Microsoft Corporation.  All rights reserved.
// See LICENSE file in the project root for full license information.
//

using System.Threading.Tasks;

namespace System.Runtime.CompilerServices
{
    internal sealed class AsyncStateMachineBox<TResult, TStateMachine> : Task<TResult>
        where TStateMachine : IAsyncStateMachine
    {
        internal TStateMachine StateMachine;

        private Action _moveNextAction;

        internal Action MoveNextAction => _moveNextAction ?? (_moveNextAction = MoveNext);

        private void MoveNext()
        {
            StateMachine.MoveNext();

            if (IsCompleted)
            {
                StateMachine = default;
            }
        }
    }

    internal static class AsyncMethodBuilderCore
    {
        internal static AsyncStateMachineBox<TResult, TStateMachine> GetBox<TResult, TStateMachine>(
            ref TStateMachine stateMachine,
            ref Task<TResult> task)
            where TStateMachine : IAsyncStateMachine
        {
            AsyncStateMachineBox<TResult, TStateMachine> box = task as AsyncStateMachineBox<TResult, TStateMachine>;

            if (box != null)
            {
                return box;
            }

            if (task != null)
            {
                throw new NotSupportedException();
            }

            box = new AsyncStateMachineBox<TResult, TStateMachine>();
            task = box;
            box.StateMachine = stateMachine;

            return box;
        }

        internal static void ValidateSetStateMachine(IAsyncStateMachine stateMachine, Task task)
        {
            if (stateMachine == null)
            {
                throw new ArgumentNullException();
            }

            if (task != null)
            {
                throw new InvalidOperationException();
            }
        }
    }

    /// <summary>
    /// Represents a builder for asynchronous methods that return a <see cref="Task"/>.
    /// This type is intended for compiler use only.
    /// </summary>
    public struct AsyncTaskMethodBuilder
    {
        private Task<VoidTaskResult> _task;

        /// <summary>
        /// Gets the <see cref="Task"/> for this builder.
        /// </summary>
        public Task Task => _task ?? (_task = new Task<VoidTaskResult>());

        /// <summary>
        /// Creates an instance of the <see cref="AsyncTaskMethodBuilder"/> class.
        /// </summary>
        /// <returns>A new instance of the builder.</returns>
        public static AsyncTaskMethodBuilder Create()
        {
            return default;
        }

        /// <summary>
        /// Begins running the builder with the associated state machine.
        /// </summary>
        /// <typeparam name="TStateMachine">The type of the state machine.</typeparam>
        /// <param name="stateMachine">The state machine instance, passed by reference.</param>
        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }

        /// <summary>
        /// Associates the builder with the specified state machine.
        /// </summary>
        /// <param name="stateMachine">The state machine instance to associate with the builder.</param>
        public void SetStateMachine(IAsyncStateMachine stateMachine)
        {
            AsyncMethodBuilderCore.ValidateSetStateMachine(stateMachine, _task);
        }

        /// <summary>
        /// Schedules the state machine to proceed to the next action when the specified awaiter completes.
        /// </summary>
        /// <typeparam name="TAwaiter">The type of the awaiter.</typeparam>
        /// <typeparam name="TStateMachine">The type of the state machine.</typeparam>
        /// <param name="awaiter">The awaiter.</param>
        /// <param name="stateMachine">The state machine.</param>
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            try
            {
                awaiter.OnCompleted(AsyncMethodBuilderCore.GetBox(ref stateMachine, ref _task).MoveNextAction);
            }
            catch (Exception e)
            {
                AsyncHelpers.ThrowAsync(e, null);
            }
        }

        /// <summary>
        /// Schedules the state machine to proceed to the next action when the specified awaiter completes.
        /// </summary>
        /// <typeparam name="TAwaiter">The type of the awaiter.</typeparam>
        /// <typeparam name="TStateMachine">The type of the state machine.</typeparam>
        /// <param name="awaiter">The awaiter.</param>
        /// <param name="stateMachine">The state machine.</param>
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            try
            {
                awaiter.UnsafeOnCompleted(AsyncMethodBuilderCore.GetBox(ref stateMachine, ref _task).MoveNextAction);
            }
            catch (Exception e)
            {
                AsyncHelpers.ThrowAsync(e, null);
            }
        }

        /// <summary>
        /// Marks the task as successfully completed.
        /// </summary>
        public void SetResult()
        {
            if (_task == null)
            {
                _task = (Task<VoidTaskResult>)Threading.Tasks.Task.CompletedTask;
            }
            else if (!_task.TrySetCompletedSuccessfully())
            {
                throw new InvalidOperationException();
            }
        }

        /// <summary>
        /// Marks the task as failed and binds the specified exception to the task.
        /// </summary>
        /// <param name="exception">The exception to bind to the task.</param>
        public void SetException(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }

            if (!(_task ?? (_task = new Task<VoidTaskResult>())).TrySetAsyncException(exception))
            {
                throw new InvalidOperationException();
            }
        }
    }

    /// <summary>
    /// Represents a builder for asynchronous methods that return a <see cref="Task{TResult}"/>.
    /// This type is intended for compiler use only.
    /// </summary>
    /// <typeparam name="TResult">The result type of the task.</typeparam>
    public struct AsyncTaskMethodBuilder<TResult>
    {
        private Task<TResult> _task;

        /// <summary>
        /// Gets the <see cref="Task{TResult}"/> for this builder.
        /// </summary>
        public Task<TResult> Task => _task ?? (_task = new Task<TResult>());

        /// <summary>
        /// Creates an instance of the <see cref="AsyncTaskMethodBuilder{TResult}"/> class.
        /// </summary>
        /// <returns>A new instance of the builder.</returns>
        public static AsyncTaskMethodBuilder<TResult> Create()
        {
            return default;
        }

        /// <summary>
        /// Begins running the builder with the associated state machine.
        /// </summary>
        /// <typeparam name="TStateMachine">The type of the state machine.</typeparam>
        /// <param name="stateMachine">The state machine instance, passed by reference.</param>
        public void Start<TStateMachine>(ref TStateMachine stateMachine) where TStateMachine : IAsyncStateMachine
        {
            stateMachine.MoveNext();
        }

        /// <summary>
        /// Associates the builder with the specified state machine.
        /// </summary>
        /// <param name="stateMachine">The state machine instance to associate with the builder.</param>
        public void SetStateMachine(IAsyncStateMachine stateMachine)
        {
            AsyncMethodBuilderCore.ValidateSetStateMachine(stateMachine, _task);
        }

        /// <summary>
        /// Schedules the state machine to proceed to the next action when the specified awaiter completes.
        /// </summary>
        /// <typeparam name="TAwaiter">The type of the awaiter.</typeparam>
        /// <typeparam name="TStateMachine">The type of the state machine.</typeparam>
        /// <param name="awaiter">The awaiter.</param>
        /// <param name="stateMachine">The state machine.</param>
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            try
            {
                awaiter.OnCompleted(AsyncMethodBuilderCore.GetBox(ref stateMachine, ref _task).MoveNextAction);
            }
            catch (Exception e)
            {
                AsyncHelpers.ThrowAsync(e, null);
            }
        }

        /// <summary>
        /// Schedules the state machine to proceed to the next action when the specified awaiter completes.
        /// </summary>
        /// <typeparam name="TAwaiter">The type of the awaiter.</typeparam>
        /// <typeparam name="TStateMachine">The type of the state machine.</typeparam>
        /// <param name="awaiter">The awaiter.</param>
        /// <param name="stateMachine">The state machine.</param>
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            try
            {
                awaiter.UnsafeOnCompleted(AsyncMethodBuilderCore.GetBox(ref stateMachine, ref _task).MoveNextAction);
            }
            catch (Exception e)
            {
                AsyncHelpers.ThrowAsync(e, null);
            }
        }

        /// <summary>
        /// Marks the task as successfully completed.
        /// </summary>
        /// <param name="result">The result to use to complete the task.</param>
        public void SetResult(TResult result)
        {
            if (_task == null)
            {
                _task = Threading.Tasks.Task.FromResult(result);
            }
            else if (!_task.TrySetResult(result))
            {
                throw new InvalidOperationException();
            }
        }

        /// <summary>
        /// Marks the task as failed and binds the specified exception to the task.
        /// </summary>
        /// <param name="exception">The exception to bind to the task.</param>
        public void SetException(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }

            if (!(_task ?? (_task = new Task<TResult>())).TrySetAsyncException(exception))
            {
                throw new InvalidOperationException();
            }
        }
    }
}
