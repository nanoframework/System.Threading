//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

namespace System.Threading.Tasks
{
    internal interface ITaskCompletionAction
    {
        void Invoke(Task completed);
    }

    internal sealed class TaskBody
    {
        internal readonly object Action;
        internal readonly CancellationToken Token;
        internal CancellationTokenRegistration Registration;

        internal TaskBody(object action, CancellationToken token)
        {
            Action = action;
            Token = token;
        }
    }

    internal sealed class ContinuationList
    {
        private object[] _items;
        private int _count;
        private readonly object _lock = new object();
        private bool _sealed;

        internal ContinuationList(object first, object second)
        {
            _items = new object[] { first, second, null, null };
            _count = 2;
        }

        internal bool TryAdd(object continuation)
        {
            lock (_lock)
            {
                if (_sealed)
                {
                    return false;
                }

                if (_count == _items.Length)
                {
                    object[] larger = new object[_count * 2];
                    Array.Copy(_items, larger, _count);
                    _items = larger;
                }

                _items[_count++] = continuation;

                return true;
            }
        }

        internal void Remove(object continuation)
        {
            lock (_lock)
            {
                if (_sealed)
                {
                    return;
                }

                for (int i = 0; i < _count; i++)
                {
                    if (ReferenceEquals(_items[i], continuation))
                    {
                        Array.Copy(_items, i + 1, _items, i, _count - i - 1);
                        _items[--_count] = null;

                        return;
                    }
                }
            }
        }

        internal object[] Seal(out int count)
        {
            lock (_lock)
            {
                _sealed = true;
                count = _count;

                return _items;
            }
        }
    }

    internal sealed class SyncContextContinuation : ITaskCompletionAction
    {
        private static readonly SendOrPostCallback s_run = RunAction;

        private readonly Action _action;
        private readonly SynchronizationContext _context;

        internal SyncContextContinuation(Action action, SynchronizationContext context)
        {
            _action = action;
            _context = context;
        }

        public void Invoke(Task completed)
        {
            if (ReferenceEquals(_context, SynchronizationContext.Current))
            {
                _action();
            }
            else
            {
                _context.Post(s_run, _action);
            }
        }

        private static void RunAction(object state)
        {
            ((Action)state)();
        }
    }

    internal abstract class ContinuationRunnerBase : ITaskCompletionAction
    {
        private static readonly WaitCallback s_run = Execute;

        protected readonly Task Antecedent;

        protected ContinuationRunnerBase(Task antecedent)
        {
            Antecedent = antecedent;
        }

        public void Invoke(Task completed)
        {
            ThreadPool.Enqueue(s_run, this);
        }

        protected abstract void Run();

        private static void Execute(object state)
        {
            ((ContinuationRunnerBase)state).Run();
        }
    }

    internal sealed class ContinuationRunner<TResult> : ContinuationRunnerBase
    {
        private readonly Func<Task, TResult> _function;

        internal readonly Task<TResult> Result;

        internal ContinuationRunner(Task antecedent, Func<Task, TResult> function) : base(antecedent)
        {
            _function = function;
            Result = new Task<TResult>();
        }

        protected override void Run()
        {
            TResult result;

            try
            {
                result = _function(Antecedent);
            }
            catch (Exception e)
            {
                Result.TrySetFaulted(new Exception[] { e });
                return;
            }

            Result.TrySetResult(result);
        }
    }

    internal sealed class UnwrapPromise<TResult> : Task<TResult>, ITaskCompletionAction
    {
        private bool _waitingForInner;

        internal UnwrapPromise(Task outer)
        {
            outer.AddContinuation(this);
        }

        public void Invoke(Task completed)
        {
            if (!_waitingForInner && completed.IsFaulted)
            {
                Exception[] errors = completed.GetExceptionArray();
                OperationCanceledException canceled = errors.Length == 1 ? errors[0] as OperationCanceledException : null;

                if (canceled != null)
                {
                    TrySetCanceledCore(canceled);
                    return;
                }
            }

            if (_waitingForInner || !completed.IsCompletedSuccessfully)
            {
                TrySetOutcomeFrom(completed);
                return;
            }

            Task inner = (Task)completed.GetResultObject();

            if (inner == null)
            {
                TrySetCanceledCore(null);
                return;
            }

            _waitingForInner = true;
            inner.AddContinuation(this);
        }
    }

    internal sealed class ErrorCollector
    {
        private Exception[] _items = new Exception[2];
        private int _count;

        internal bool Canceled;
        internal OperationCanceledException CanceledException;

        internal void Add(Task task)
        {
            if (task.IsFaulted)
            {
                Exception[] errors = task.GetExceptionArray();

                for (int i = 0; i < errors.Length; i++)
                {
                    if (_count == _items.Length)
                    {
                        Exception[] larger = new Exception[_count * 2];
                        Array.Copy(_items, larger, _count);
                        _items = larger;
                    }

                    _items[_count++] = errors[i];
                }
            }
            else if (task.IsCanceled)
            {
                Canceled = true;

                if (CanceledException == null)
                {
                    CanceledException = task.GetCancellationException();
                }
            }
        }

        internal Exception[] ToArray()
        {
            if (_count == 0)
            {
                return null;
            }

            Exception[] result = new Exception[_count];
            Array.Copy(_items, result, _count);

            return result;
        }
    }

    internal sealed class WhenAllPromise : Task<VoidTaskResult>, ITaskCompletionAction
    {
        private readonly Task[] _tasks;
        private int _remaining;

        internal WhenAllPromise(Task[] tasks)
        {
            _tasks = tasks;
            _remaining = tasks.Length;

            for (int i = 0; i < tasks.Length; i++)
            {
                tasks[i].AddContinuation(this);
            }
        }

        public void Invoke(Task completed)
        {
            if (Interlocked.Decrement(ref _remaining) != 0)
            {
                return;
            }

            ErrorCollector collector = new ErrorCollector();

            for (int i = 0; i < _tasks.Length; i++)
            {
                collector.Add(_tasks[i]);
            }

            Exception[] errors = collector.ToArray();

            if (errors != null)
            {
                TrySetFaulted(errors);
            }
            else if (collector.Canceled)
            {
                TrySetCanceledCore(collector.CanceledException);
            }
            else
            {
                TrySetCompletedSuccessfully();
            }
        }
    }

    internal sealed class WhenAllPromise<TResult> : Task<TResult[]>, ITaskCompletionAction
    {
        private readonly Task[] _tasks;
        private int _remaining;

        internal WhenAllPromise(Task[] tasks)
        {
            _tasks = tasks;
            _remaining = tasks.Length;

            for (int i = 0; i < tasks.Length; i++)
            {
                tasks[i].AddContinuation(this);
            }
        }

        public void Invoke(Task completed)
        {
            if (Interlocked.Decrement(ref _remaining) != 0)
            {
                return;
            }

            ErrorCollector collector = new ErrorCollector();

            for (int i = 0; i < _tasks.Length; i++)
            {
                collector.Add(_tasks[i]);
            }

            Exception[] errors = collector.ToArray();

            if (errors != null)
            {
                TrySetFaulted(errors);
            }
            else if (collector.Canceled)
            {
                TrySetCanceledCore(collector.CanceledException);
            }
            else
            {
                TResult[] results = new TResult[_tasks.Length];

                for (int i = 0; i < results.Length; i++)
                {
                    results[i] = ((Task<TResult>)_tasks[i])._result;
                }

                TrySetResult(results);
            }
        }
    }

    internal sealed class WhenAnyPromise : Task<Task>, ITaskCompletionAction
    {
        private readonly Task[] _tasks;

        internal WhenAnyPromise(Task[] tasks)
        {
            _tasks = tasks;

            for (int i = 0; i < tasks.Length && !IsCompleted; i++)
            {
                tasks[i].AddContinuation(this);
            }

            if (IsCompleted)
            {
                Detach();
            }
        }

        public void Invoke(Task completed)
        {
            if (TrySetResult(completed))
            {
                Detach();
            }
        }

        private void Detach()
        {
            for (int i = 0; i < _tasks.Length; i++)
            {
                _tasks[i].RemoveContinuation(this);
            }
        }
    }

    internal sealed class WhenAnyPromise<TResult> : Task<Task<TResult>>, ITaskCompletionAction
    {
        private readonly Task[] _tasks;

        internal WhenAnyPromise(Task[] tasks)
        {
            _tasks = tasks;

            for (int i = 0; i < tasks.Length && !IsCompleted; i++)
            {
                tasks[i].AddContinuation(this);
            }

            if (IsCompleted)
            {
                Detach();
            }
        }

        public void Invoke(Task completed)
        {
            if (TrySetResult((Task<TResult>)completed))
            {
                Detach();
            }
        }

        private void Detach()
        {
            for (int i = 0; i < _tasks.Length; i++)
            {
                _tasks[i].RemoveContinuation(this);
            }
        }
    }

    internal sealed class DelayPromise : Task<VoidTaskResult>
    {
        private static readonly TimerCallback s_timerCallback = OnTimer;
        private static readonly WaitCallback s_completeCallback = Complete;

        private readonly Timer _timer;
        private CancellationTokenRegistration _registration;
        private readonly bool _registered;
        private readonly CancellationToken _token;

        internal DelayPromise(int millisecondsDelay, CancellationToken cancellationToken)
        {
            _token = cancellationToken;

            if (cancellationToken.CanBeCanceled)
            {
                _registration = cancellationToken.Register(OnCanceled);
                _registered = true;
            }

            if (millisecondsDelay != Timeout.Infinite)
            {
                _timer = new Timer(s_timerCallback, this, millisecondsDelay, Timeout.Infinite);
            }

            if (IsCompleted)
            {
                Cleanup();
            }
        }

        private static void OnTimer(object state)
        {
            ThreadPool.Enqueue(s_completeCallback, state);
        }

        private static void Complete(object state)
        {
            DelayPromise promise = (DelayPromise)state;

            if (promise.TrySetCompletedSuccessfully())
            {
                promise.Cleanup();
            }
        }

        private void OnCanceled()
        {
            if (TrySetCanceledCore(new TaskCanceledException(this, _token)))
            {
                Cleanup();
            }
        }

        private void Cleanup()
        {
            Timer timer = _timer;

            if (timer != null)
            {
                timer.Dispose();
            }

            if (_registered)
            {
                _registration.Dispose();
            }
        }
    }
}
