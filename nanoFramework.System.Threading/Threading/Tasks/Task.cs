//
// Copyright (c) .NET Foundation and Contributors
// Portions Copyright (c) Microsoft Corporation.  All rights reserved.
// See LICENSE file in the project root for full license information.
//

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace System.Threading.Tasks
{
    /// <summary>
    /// Represents an asynchronous operation.
    /// </summary>
    public class Task
    {
        internal const int StateCreated = 0;
        internal const int StateWaitingForActivation = 1;
        internal const int StateWaitingToRun = 2;
        internal const int StateRunning = 3;
        internal const int StateCompleting = 4;
        internal const int StateRanToCompletion = 5;
        internal const int StateCanceled = 6;
        internal const int StateFaulted = 7;

        internal static readonly object s_completedSentinel = new object();
        private static readonly WaitCallback s_executeCallback = ExecuteCallback;
        internal static readonly Task s_completedTask = new Task<VoidTaskResult>(default(VoidTaskResult), true);

        private int _state;
        private object _continuation;
        // Action or TaskBody until it runs, then Exception[] or AggregateException when faulted or canceled
        private object _payload;

        internal Task()
        {
            _state = StateWaitingForActivation;
        }

        internal Task(int finalState)
        {
            _state = finalState;
            _continuation = s_completedSentinel;
        }

        /// <summary>
        /// Initializes a new <see cref="Task"/> with the specified action.
        /// </summary>
        /// <param name="action">The delegate that represents the code to execute in the task.</param>
        public Task(Action action) : this(action, default)
        {
        }

        /// <summary>
        /// Initializes a new <see cref="Task"/> with the specified action and <see cref="CancellationToken"/>.
        /// </summary>
        /// <param name="action">The delegate that represents the code to execute in the task.</param>
        /// <param name="cancellationToken">The <see cref="CancellationToken"/> that the new task will observe.</param>
        public Task(Action action, CancellationToken cancellationToken)
        {
            if (action == null)
            {
                throw new ArgumentNullException();
            }

            InitializeBody(action, cancellationToken);
        }

        internal void InitializeBody(object action, CancellationToken cancellationToken)
        {
            _state = StateCreated;

            if (!cancellationToken.CanBeCanceled)
            {
                _payload = action;
                return;
            }

            TaskBody body = new TaskBody(action, cancellationToken);
            _payload = body;

            if (cancellationToken.IsCancellationRequested)
            {
                CancelBeforeStart();
            }
            else
            {
                body.Registration = cancellationToken.Register(CancelBeforeStart);
            }
        }

        /// <summary>
        /// Gets the <see cref="TaskStatus"/> of this task.
        /// </summary>
        public TaskStatus Status
        {
            get
            {
                int state = _state;
                return state == StateCompleting ? TaskStatus.Running : (TaskStatus)state;
            }
        }

        /// <summary>
        /// Gets a value that indicates whether the task has completed.
        /// </summary>
        public bool IsCompleted => _state >= StateRanToCompletion;

        /// <summary>
        /// Gets whether the task ran to completion.
        /// </summary>
        public bool IsCompletedSuccessfully => _state == StateRanToCompletion;

        /// <summary>
        /// Gets whether the task has completed due to an unhandled exception.
        /// </summary>
        public bool IsFaulted => _state == StateFaulted;

        /// <summary>
        /// Gets whether the task has completed due to being canceled.
        /// </summary>
        public bool IsCanceled => _state == StateCanceled;

        /// <summary>
        /// Gets the <see cref="AggregateException"/> that caused the task to end prematurely.
        /// </summary>
        /// <value>
        /// The exception, or <see langword="null"/> if the task did not fault.
        /// </value>
        public AggregateException Exception
        {
            get
            {
                if (_state != StateFaulted)
                {
                    return null;
                }

                object payload = _payload;
                AggregateException aggregate = payload as AggregateException;

                if (aggregate != null)
                {
                    return aggregate;
                }

                aggregate = new AggregateException((Exception[])payload);
                Interlocked.CompareExchange(ref _payload, aggregate, payload);

                return (AggregateException)_payload;
            }
        }

        /// <summary>
        /// Gets a task that has already completed successfully.
        /// </summary>
        public static Task CompletedTask => s_completedTask;

        /// <summary>
        /// Starts the task, scheduling it for execution on the thread pool.
        /// </summary>
        public void Start()
        {
            if (Interlocked.CompareExchange(ref _state, StateWaitingToRun, StateCreated) != StateCreated)
            {
                throw new InvalidOperationException();
            }

            ThreadPool.Enqueue(s_executeCallback, this);
        }

        private static void ExecuteCallback(object state)
        {
            ((Task)state).ExecuteEntry();
        }

        private void ExecuteEntry()
        {
            if (Interlocked.CompareExchange(ref _state, StateRunning, StateWaitingToRun) != StateWaitingToRun)
            {
                return;
            }

            object payload = _payload;
            TaskBody body = payload as TaskBody;

            try
            {
                InnerInvoke(body != null ? body.Action : payload);
            }
            catch (Exception e)
            {
                OnBodyFailed(e, body);
                return;
            }

            if (body != null)
            {
                body.Registration.Dispose();
            }

            if (TryClaim())
            {
                FinishSuccessfully();
            }
        }

        internal virtual void InnerInvoke(object action)
        {
            ((Action)action)();
        }

        private void OnBodyFailed(Exception e, TaskBody body)
        {
            OperationCanceledException canceled = e as OperationCanceledException;

            if (body != null)
            {
                body.Registration.Dispose();

                if (canceled != null
                    && body.Token.IsCancellationRequested
                    && canceled.CancellationToken.Equals(body.Token))
                {
                    TrySetCanceledCore(canceled);
                    return;
                }
            }

            TrySetFaulted(new Exception[] { e });
        }

        private void CancelBeforeStart()
        {
            while (true)
            {
                int state = _state;

                if (state != StateCreated && state != StateWaitingToRun)
                {
                    return;
                }

                TaskBody body = _payload as TaskBody;

                if (Interlocked.CompareExchange(ref _state, StateCompleting, state) == state)
                {
                    _payload = body == null ? null : new Exception[] { new TaskCanceledException(this, body.Token) };
                    Finish(StateCanceled);
                    return;
                }
            }
        }

        internal bool TryClaim()
        {
            while (true)
            {
                int state = _state;

                if (state >= StateCompleting)
                {
                    return false;
                }

                if (Interlocked.CompareExchange(ref _state, StateCompleting, state) == state)
                {
                    return true;
                }
            }
        }

        internal void Finish(int finalState)
        {
            _state = finalState;
            WaitHandle.SignalObject(this);
            RunContinuations();
        }

        internal bool TrySetCompletedSuccessfully()
        {
            if (!TryClaim())
            {
                return false;
            }

            FinishSuccessfully();

            return true;
        }

        internal void FinishSuccessfully()
        {
            _payload = null;
            Finish(StateRanToCompletion);
        }

        internal bool TrySetFaulted(Exception[] exceptions)
        {
            if (!TryClaim())
            {
                return false;
            }

            _payload = exceptions;
            Finish(StateFaulted);

            return true;
        }

        internal bool TrySetCanceledCore(OperationCanceledException canceled)
        {
            if (!TryClaim())
            {
                return false;
            }

            _payload = canceled == null ? null : new Exception[] { canceled };
            Finish(StateCanceled);

            return true;
        }

        internal bool TrySetAsyncException(Exception exception)
        {
            OperationCanceledException canceled = exception as OperationCanceledException;

            return canceled != null
                ? TrySetCanceledCore(canceled)
                : TrySetFaulted(new Exception[] { exception });
        }

        internal virtual bool TrySetResultFrom(Task completed)
        {
            return TrySetCompletedSuccessfully();
        }

        internal virtual object GetResultObject()
        {
            return null;
        }

        internal bool TrySetOutcomeFrom(Task completed)
        {
            switch (completed._state)
            {
                case StateRanToCompletion:
                    return TrySetResultFrom(completed);

                case StateCanceled:
                    return TrySetCanceledCore(completed.GetCancellationException());

                default:
                    return TrySetFaulted(completed.GetExceptionArray());
            }
        }

        internal OperationCanceledException GetCancellationException()
        {
            Exception[] exceptions = _payload as Exception[];

            return exceptions == null ? null : (OperationCanceledException)exceptions[0];
        }

        internal CancellationToken GetCancellationToken()
        {
            if (_state != StateCanceled)
            {
                return default;
            }

            OperationCanceledException canceled = GetCancellationException();

            return canceled == null ? default : canceled.CancellationToken;
        }

        internal Exception[] GetExceptionArray()
        {
            object payload = _payload;
            AggregateException aggregate = payload as AggregateException;

            return aggregate != null ? aggregate.CopyInnerExceptions() : (Exception[])payload;
        }

        internal void ThrowIfExceptional(bool includeCanceled)
        {
            int state = _state;

            if (state == StateFaulted)
            {
                throw new AggregateException((Exception[])GetExceptionArray().Clone());
            }

            if (state == StateCanceled && includeCanceled)
            {
                throw new AggregateException(new Exception[] { new TaskCanceledException(this) });
            }
        }

        internal void ThrowForNonSuccess()
        {
            int state = _state;

            if (state == StateCanceled)
            {
                OperationCanceledException canceled = GetCancellationException();

                if (canceled != null)
                {
                    ExceptionDispatchInfo.Capture(canceled).Throw();
                }

                throw new TaskCanceledException(this);
            }

            if (state == StateFaulted)
            {
                ExceptionDispatchInfo.Capture(GetExceptionArray()[0]).Throw();
            }
        }

        internal void ValidateEnd()
        {
            if (_state != StateRanToCompletion)
            {
                if (_state < StateRanToCompletion)
                {
                    InternalWait(Timeout.Infinite);
                }

                ThrowForNonSuccess();
            }
        }

        internal bool InternalWait(int millisecondsTimeout)
        {
            return IsCompleted || WaitHandle.WaitObject(this, millisecondsTimeout);
        }

        /// <summary>
        /// Waits for the task to complete execution.
        /// </summary>
        /// <exception cref="AggregateException">The task was canceled or an exception was thrown during its execution.</exception>
        public void Wait()
        {
            Wait(Timeout.Infinite);
        }

        /// <summary>
        /// Waits for the task to complete execution within a specified number of milliseconds.
        /// </summary>
        /// <param name="millisecondsTimeout">The number of milliseconds to wait, or <see cref="Timeout.Infinite"/> to wait indefinitely.</param>
        /// <returns><see langword="true"/> if the task completed within the allotted time; otherwise <see langword="false"/>.</returns>
        public bool Wait(int millisecondsTimeout)
        {
            if (millisecondsTimeout < -1)
            {
                throw new ArgumentOutOfRangeException();
            }

            if (!InternalWait(millisecondsTimeout))
            {
                return false;
            }

            ThrowIfExceptional(true);

            return true;
        }

        /// <summary>
        /// Waits for the task to complete execution within a specified time interval.
        /// </summary>
        /// <param name="timeout">The time to wait, or a <see cref="TimeSpan"/> that represents -1 milliseconds to wait indefinitely.</param>
        /// <returns><see langword="true"/> if the task completed within the allotted time; otherwise <see langword="false"/>.</returns>
        public bool Wait(TimeSpan timeout)
        {
            return Wait(ToMilliseconds(timeout));
        }

        /// <summary>
        /// Waits for the task to complete execution, observing a <see cref="CancellationToken"/>.
        /// </summary>
        /// <param name="cancellationToken">The token to observe while waiting.</param>
        public void Wait(CancellationToken cancellationToken)
        {
            Wait(Timeout.Infinite, cancellationToken);
        }

        /// <summary>
        /// Waits for the task to complete execution within a specified number of milliseconds, observing a <see cref="CancellationToken"/>.
        /// </summary>
        /// <param name="millisecondsTimeout">The number of milliseconds to wait, or <see cref="Timeout.Infinite"/> to wait indefinitely.</param>
        /// <param name="cancellationToken">The token to observe while waiting.</param>
        /// <returns><see langword="true"/> if the task completed within the allotted time; otherwise <see langword="false"/>.</returns>
        public bool Wait(int millisecondsTimeout, CancellationToken cancellationToken)
        {
            if (millisecondsTimeout < -1)
            {
                throw new ArgumentOutOfRangeException();
            }

            if (!cancellationToken.CanBeCanceled)
            {
                return Wait(millisecondsTimeout);
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (!IsCompleted)
            {
                object gate = new object();
                Action signal = () => WaitHandle.SignalObject(gate);
                CancellationTokenRegistration registration = cancellationToken.Register(signal);

                try
                {
                    AddContinuation(signal);

                    if (!WaitHandle.WaitObject(gate, millisecondsTimeout))
                    {
                        return false;
                    }
                }
                finally
                {
                    registration.Dispose();
                    RemoveContinuation(signal);
                }

                if (!IsCompleted)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            ThrowIfExceptional(true);

            return true;
        }

        internal static int ToMilliseconds(TimeSpan timeout)
        {
            long milliseconds = (long)timeout.TotalMilliseconds;

            if (milliseconds < -1 || milliseconds > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException();
            }

            return (int)milliseconds;
        }

        /// <summary>
        /// Gets an awaiter used to await this <see cref="Task"/>.
        /// </summary>
        /// <returns>An awaiter instance.</returns>
        public TaskAwaiter GetAwaiter()
        {
            return new TaskAwaiter(this);
        }

        /// <summary>
        /// Configures an awaiter used to await this <see cref="Task"/>.
        /// </summary>
        /// <param name="continueOnCapturedContext"><see langword="true"/> to attempt to marshal the continuation back to the original context captured; otherwise <see langword="false"/>.</param>
        /// <returns>An object used to await this task.</returns>
        public ConfiguredTaskAwaitable ConfigureAwait(bool continueOnCapturedContext)
        {
            return new ConfiguredTaskAwaitable(this, continueOnCapturedContext);
        }

        internal void AwaitOnCompleted(Action continuation, bool continueOnCapturedContext)
        {
            object target = continuation;

            if (continueOnCapturedContext)
            {
                SynchronizationContext context = SynchronizationContext.Current;

                if (context != null && !ReferenceEquals(context.GetType(), typeof(SynchronizationContext)))
                {
                    target = new SyncContextContinuation(continuation, context);
                }
            }

            AddContinuation(target);
        }

        internal void AddContinuation(object continuation)
        {
            if (!TryAddContinuation(continuation))
            {
                InvokeContinuation(continuation);
            }
        }

        internal void RemoveContinuation(object continuation)
        {
            while (true)
            {
                object current = _continuation;

                if (current == null || ReferenceEquals(current, s_completedSentinel))
                {
                    return;
                }

                if (ReferenceEquals(current, continuation))
                {
                    if (ReferenceEquals(Interlocked.CompareExchange(ref _continuation, null, current), current))
                    {
                        return;
                    }

                    continue;
                }

                ContinuationList list = current as ContinuationList;

                if (list != null)
                {
                    list.Remove(continuation);
                }

                return;
            }
        }

        private bool TryAddContinuation(object continuation)
        {
            while (true)
            {
                object current = _continuation;

                if (ReferenceEquals(current, s_completedSentinel))
                {
                    return false;
                }

                if (current == null)
                {
                    if (Interlocked.CompareExchange(ref _continuation, continuation, null) == null)
                    {
                        return true;
                    }

                    continue;
                }

                ContinuationList list = current as ContinuationList;

                if (list == null)
                {
                    list = new ContinuationList(current, continuation);

                    if (ReferenceEquals(Interlocked.CompareExchange(ref _continuation, list, current), current))
                    {
                        return true;
                    }

                    continue;
                }

                return list.TryAdd(continuation);
            }
        }

        private void RunContinuations()
        {
            object continuation = Interlocked.Exchange(ref _continuation, s_completedSentinel);

            if (continuation == null)
            {
                return;
            }

            ContinuationList list = continuation as ContinuationList;

            if (list == null)
            {
                InvokeContinuation(continuation);
                return;
            }

            int count;
            object[] items = list.Seal(out count);

            for (int i = 0; i < count; i++)
            {
                InvokeContinuation(items[i]);
            }
        }

        private void InvokeContinuation(object continuation)
        {
            try
            {
                Action action = continuation as Action;

                if (action != null)
                {
                    action();
                }
                else
                {
                    ((ITaskCompletionAction)continuation).Invoke(this);
                }
            }
            catch (Exception e)
            {
                AsyncHelpers.ThrowAsync(e, null);
            }
        }

        /// <summary>
        /// Creates a continuation that executes when the target task completes.
        /// </summary>
        /// <param name="continuationAction">An action to run when the task completes. When run, the delegate is passed the completed task as an argument.</param>
        /// <returns>A new continuation task.</returns>
        public Task ContinueWith(Action<Task> continuationAction)
        {
            if (continuationAction == null)
            {
                throw new ArgumentNullException();
            }

            return ContinueWithCore<VoidTaskResult>(t =>
            {
                continuationAction(t);
                return default(VoidTaskResult);
            });
        }

        /// <summary>
        /// Creates a continuation that executes when the target task completes.
        /// </summary>
        /// <typeparam name="TResult">The type of the result produced by the continuation.</typeparam>
        /// <param name="continuationFunction">A function to run when the task completes. When run, the delegate is passed the completed task as an argument.</param>
        /// <returns>A new continuation task.</returns>
        public Task<TResult> ContinueWith<TResult>(Func<Task, TResult> continuationFunction)
        {
            if (continuationFunction == null)
            {
                throw new ArgumentNullException();
            }

            return ContinueWithCore(continuationFunction);
        }

        internal Task<TResult> ContinueWithCore<TResult>(Func<Task, TResult> continuation)
        {
            ContinuationRunner<TResult> runner = new ContinuationRunner<TResult>(this, continuation);
            AddContinuation(runner);

            return runner.Result;
        }

        /// <summary>
        /// Queues the specified work to run on the thread pool and returns a <see cref="Task"/> that represents that work.
        /// </summary>
        /// <param name="action">The work to execute asynchronously.</param>
        /// <returns>A task that represents the work queued to execute in the thread pool.</returns>
        public static Task Run(Action action)
        {
            return Run(action, default);
        }

        /// <summary>
        /// Queues the specified work to run on the thread pool and returns a <see cref="Task"/> that represents that work.
        /// </summary>
        /// <param name="action">The work to execute asynchronously.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the work if it has not yet started.</param>
        /// <returns>A task that represents the work queued to execute in the thread pool.</returns>
        public static Task Run(Action action, CancellationToken cancellationToken)
        {
            if (action == null)
            {
                throw new ArgumentNullException();
            }

            Task task = new Task(action, cancellationToken);
            task.StartIfNotCanceled();

            return task;
        }

        /// <summary>
        /// Queues the specified work to run on the thread pool and returns a <see cref="Task{TResult}"/> that represents that work.
        /// </summary>
        /// <typeparam name="TResult">The return type of the task.</typeparam>
        /// <param name="function">The work to execute asynchronously.</param>
        /// <returns>A task that represents the work queued to execute in the thread pool.</returns>
        public static Task<TResult> Run<TResult>(Func<TResult> function)
        {
            return Run(function, default);
        }

        /// <summary>
        /// Queues the specified work to run on the thread pool and returns a <see cref="Task{TResult}"/> that represents that work.
        /// </summary>
        /// <typeparam name="TResult">The return type of the task.</typeparam>
        /// <param name="function">The work to execute asynchronously.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the work if it has not yet started.</param>
        /// <returns>A task that represents the work queued to execute in the thread pool.</returns>
        public static Task<TResult> Run<TResult>(Func<TResult> function, CancellationToken cancellationToken)
        {
            if (function == null)
            {
                throw new ArgumentNullException();
            }

            Task<TResult> task = new Task<TResult>(function, cancellationToken);
            task.StartIfNotCanceled();

            return task;
        }

        /// <summary>
        /// Queues the specified work to run on the thread pool and returns a proxy for the <see cref="Task"/> returned by <paramref name="function"/>.
        /// </summary>
        /// <param name="function">The work to execute asynchronously.</param>
        /// <returns>A task that represents a proxy for the task returned by <paramref name="function"/>.</returns>
        public static Task Run(Func<Task> function)
        {
            return Run(function, default);
        }

        /// <summary>
        /// Queues the specified work to run on the thread pool and returns a proxy for the <see cref="Task"/> returned by <paramref name="function"/>.
        /// </summary>
        /// <param name="function">The work to execute asynchronously.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the work if it has not yet started.</param>
        /// <returns>A task that represents a proxy for the task returned by <paramref name="function"/>.</returns>
        public static Task Run(Func<Task> function, CancellationToken cancellationToken)
        {
            if (function == null)
            {
                throw new ArgumentNullException();
            }

            return new UnwrapPromise<VoidTaskResult>(Run<Task>(function, cancellationToken));
        }

        /// <summary>
        /// Queues the specified work to run on the thread pool and returns a proxy for the <see cref="Task{TResult}"/> returned by <paramref name="function"/>.
        /// </summary>
        /// <typeparam name="TResult">The type of the result returned by the proxy task.</typeparam>
        /// <param name="function">The work to execute asynchronously.</param>
        /// <returns>A task that represents a proxy for the task returned by <paramref name="function"/>.</returns>
        public static Task<TResult> Run<TResult>(Func<Task<TResult>> function)
        {
            return Run(function, default);
        }

        /// <summary>
        /// Queues the specified work to run on the thread pool and returns a proxy for the <see cref="Task{TResult}"/> returned by <paramref name="function"/>.
        /// </summary>
        /// <typeparam name="TResult">The type of the result returned by the proxy task.</typeparam>
        /// <param name="function">The work to execute asynchronously.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the work if it has not yet started.</param>
        /// <returns>A task that represents a proxy for the task returned by <paramref name="function"/>.</returns>
        public static Task<TResult> Run<TResult>(Func<Task<TResult>> function, CancellationToken cancellationToken)
        {
            if (function == null)
            {
                throw new ArgumentNullException();
            }

            return new UnwrapPromise<TResult>(Run<Task<TResult>>(function, cancellationToken));
        }

        internal void StartIfNotCanceled()
        {
            int state = Interlocked.CompareExchange(ref _state, StateWaitingToRun, StateCreated);

            if (state == StateCreated)
            {
                ThreadPool.Enqueue(s_executeCallback, this);
            }
            else if (state != StateCompleting && state != StateCanceled)
            {
                throw new InvalidOperationException();
            }
        }

        /// <summary>
        /// Creates a task that completes after a specified time interval.
        /// </summary>
        /// <param name="millisecondsDelay">The number of milliseconds to wait before completing the returned task, or -1 to wait indefinitely.</param>
        /// <returns>A task that represents the time delay.</returns>
        public static Task Delay(int millisecondsDelay)
        {
            return Delay(millisecondsDelay, default);
        }

        /// <summary>
        /// Creates a task that completes after a specified time interval.
        /// </summary>
        /// <param name="delay">The time span to wait before completing the returned task, or -1 millisecond to wait indefinitely.</param>
        /// <returns>A task that represents the time delay.</returns>
        public static Task Delay(TimeSpan delay)
        {
            return Delay(ToMilliseconds(delay), default);
        }

        /// <summary>
        /// Creates a task that completes after a time delay.
        /// </summary>
        /// <param name="delay">The time span to wait before completing the returned task, or -1 millisecond to wait indefinitely.</param>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for the task to complete.</param>
        /// <returns>A task that represents the time delay.</returns>
        public static Task Delay(TimeSpan delay, CancellationToken cancellationToken)
        {
            return Delay(ToMilliseconds(delay), cancellationToken);
        }

        /// <summary>
        /// Creates a cancellable task that completes after a specified time interval.
        /// </summary>
        /// <param name="millisecondsDelay">The number of milliseconds to wait before completing the returned task, or -1 to wait indefinitely.</param>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for the task to complete.</param>
        /// <returns>A task that represents the time delay.</returns>
        public static Task Delay(int millisecondsDelay, CancellationToken cancellationToken)
        {
            if (millisecondsDelay < -1)
            {
                throw new ArgumentOutOfRangeException();
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled(cancellationToken);
            }

            if (millisecondsDelay == 0)
            {
                return CompletedTask;
            }

            return new DelayPromise(millisecondsDelay, cancellationToken);
        }

        /// <summary>
        /// Creates an awaitable task that asynchronously yields back to the current context when awaited.
        /// </summary>
        /// <returns>A context that, when awaited, will asynchronously transition back into the current context at the time of the await.</returns>
        public static YieldAwaitable Yield()
        {
            return default;
        }

        /// <summary>
        /// Creates a <see cref="Task{TResult}"/> that's completed successfully with the specified result.
        /// </summary>
        /// <typeparam name="TResult">The type of the result returned by the task.</typeparam>
        /// <param name="result">The result to store into the completed task.</param>
        /// <returns>The successfully completed task.</returns>
        public static Task<TResult> FromResult<TResult>(TResult result)
        {
            return new Task<TResult>(result, true);
        }

        /// <summary>
        /// Creates a <see cref="Task"/> that has completed with a specified exception.
        /// </summary>
        /// <param name="exception">The exception with which to complete the task.</param>
        /// <returns>The faulted task.</returns>
        public static Task FromException(Exception exception)
        {
            return FromException<VoidTaskResult>(exception);
        }

        /// <summary>
        /// Creates a <see cref="Task{TResult}"/> that's completed with a specified exception.
        /// </summary>
        /// <typeparam name="TResult">The type of the result returned by the task.</typeparam>
        /// <param name="exception">The exception with which to complete the task.</param>
        /// <returns>The faulted task.</returns>
        public static Task<TResult> FromException<TResult>(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }

            Task<TResult> task = new Task<TResult>();
            task.TrySetFaulted(new Exception[] { exception });

            return task;
        }

        /// <summary>
        /// Creates a <see cref="Task"/> that's completed due to cancellation with a specified cancellation token.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token with which to complete the task.</param>
        /// <returns>The canceled task.</returns>
        public static Task FromCanceled(CancellationToken cancellationToken)
        {
            return FromCanceled<VoidTaskResult>(cancellationToken);
        }

        /// <summary>
        /// Creates a <see cref="Task{TResult}"/> that's completed due to cancellation with a specified cancellation token.
        /// </summary>
        /// <typeparam name="TResult">The type of the result returned by the task.</typeparam>
        /// <param name="cancellationToken">The cancellation token with which to complete the task.</param>
        /// <returns>The canceled task.</returns>
        public static Task<TResult> FromCanceled<TResult>(CancellationToken cancellationToken)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                throw new ArgumentOutOfRangeException();
            }

            Task<TResult> task = new Task<TResult>();
            task.TrySetCanceledCore(new TaskCanceledException(task, cancellationToken));

            return task;
        }

        /// <summary>
        /// Creates a task that will complete when all of the supplied tasks have completed.
        /// </summary>
        /// <param name="tasks">The tasks to wait on for completion.</param>
        /// <returns>A task that represents the completion of all of the supplied tasks.</returns>
        public static Task WhenAll(params Task[] tasks)
        {
            Task[] copy = CopyTasks(tasks);

            return copy.Length == 0 ? CompletedTask : new WhenAllPromise(copy);
        }

        /// <summary>
        /// Creates a task that will complete when all of the supplied tasks have completed.
        /// </summary>
        /// <param name="tasks">The tasks to wait on for completion.</param>
        /// <returns>A task that represents the completion of all of the supplied tasks.</returns>
        public static Task WhenAll(IEnumerable<Task> tasks)
        {
            return WhenAll(ToTasks(tasks));
        }

        /// <summary>
        /// Creates a task that will complete when all of the supplied tasks have completed.
        /// </summary>
        /// <typeparam name="TResult">The type of the completed task.</typeparam>
        /// <param name="tasks">The tasks to wait on for completion.</param>
        /// <returns>A task that represents the completion of all of the supplied tasks.</returns>
        public static Task<TResult[]> WhenAll<TResult>(params Task<TResult>[] tasks)
        {
            return WhenAllResults<TResult>(CopyTasks(tasks));
        }

        private static Task<TResult[]> WhenAllResults<TResult>(Task[] copy)
        {
            return copy.Length == 0 ? new Task<TResult[]>(new TResult[0], true) : new WhenAllPromise<TResult>(copy);
        }

        /// <summary>
        /// Creates a task that will complete when all of the supplied tasks have completed.
        /// </summary>
        /// <typeparam name="TResult">The type of the completed task.</typeparam>
        /// <param name="tasks">The tasks to wait on for completion.</param>
        /// <returns>A task that represents the completion of all of the supplied tasks.</returns>
        public static Task<TResult[]> WhenAll<TResult>(IEnumerable<Task<TResult>> tasks)
        {
            return WhenAllResults<TResult>(ToTasks(tasks));
        }

        /// <summary>
        /// Creates a task that will complete when any of the supplied tasks have completed.
        /// </summary>
        /// <param name="tasks">The tasks to wait on for completion.</param>
        /// <returns>A task that represents the completion of one of the supplied tasks. The return task's Result is the task that completed.</returns>
        public static Task<Task> WhenAny(params Task[] tasks)
        {
            Task[] copy = CopyTasks(tasks);

            if (copy.Length == 0)
            {
                throw new ArgumentException();
            }

            return new WhenAnyPromise(copy);
        }

        /// <summary>
        /// Creates a task that will complete when any of the supplied tasks have completed.
        /// </summary>
        /// <param name="tasks">The tasks to wait on for completion.</param>
        /// <returns>A task that represents the completion of one of the supplied tasks. The return task's Result is the task that completed.</returns>
        public static Task<Task> WhenAny(IEnumerable<Task> tasks)
        {
            return WhenAny(ToTasks(tasks));
        }

        /// <summary>
        /// Creates a task that will complete when any of the supplied tasks have completed.
        /// </summary>
        /// <typeparam name="TResult">The type of the completed task.</typeparam>
        /// <param name="tasks">The tasks to wait on for completion.</param>
        /// <returns>A task that represents the completion of one of the supplied tasks. The return task's Result is the task that completed.</returns>
        public static Task<Task<TResult>> WhenAny<TResult>(params Task<TResult>[] tasks)
        {
            return WhenAnyResult<TResult>(CopyTasks(tasks));
        }

        private static Task<Task<TResult>> WhenAnyResult<TResult>(Task[] copy)
        {
            if (copy.Length == 0)
            {
                throw new ArgumentException();
            }

            return new WhenAnyPromise<TResult>(copy);
        }

        /// <summary>
        /// Creates a task that will complete when any of the supplied tasks have completed.
        /// </summary>
        /// <typeparam name="TResult">The type of the completed task.</typeparam>
        /// <param name="tasks">The tasks to wait on for completion.</param>
        /// <returns>A task that represents the completion of one of the supplied tasks. The return task's Result is the task that completed.</returns>
        public static Task<Task<TResult>> WhenAny<TResult>(IEnumerable<Task<TResult>> tasks)
        {
            return WhenAnyResult<TResult>(ToTasks(tasks));
        }

        private static Task[] CopyTasks(Task[] tasks)
        {
            if (tasks == null)
            {
                throw new ArgumentNullException();
            }

            Task[] copy = new Task[tasks.Length];

            for (int i = 0; i < copy.Length; i++)
            {
                if (tasks[i] == null)
                {
                    throw new ArgumentException();
                }

                copy[i] = tasks[i];
            }

            return copy;
        }

        private static Task[] ToTasks<T>(IEnumerable<T> source) where T : Task
        {
            if (source == null)
            {
                throw new ArgumentNullException();
            }

            Task[] array = source as Task[];

            if (array != null)
            {
                return CopyTasks(array);
            }

            Task[] items = new Task[4];
            int count = 0;

            IEnumerator<T> enumerator = source.GetEnumerator();

            try
            {
                while (enumerator.MoveNext())
                {
                    if (enumerator.Current == null)
                    {
                        throw new ArgumentException();
                    }

                    if (count == items.Length)
                    {
                        Task[] larger = new Task[count * 2];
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

            Task[] result = new Task[count];
            Array.Copy(items, result, count);

            return result;
        }
    }
}
