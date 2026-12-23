//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

using System.Collections;
using nanoFramework.TestFramework;

namespace System.Threading.Tasks.Tests
{
    internal static class Support
    {
        internal const int WaitMilliseconds = 20000;

        internal static void Done(Task task)
        {
            Assert.IsTrue(task.Wait(WaitMilliseconds), "task did not complete in time");
        }

        internal static TResult Done<TResult>(Task<TResult> task)
        {
            Assert.IsTrue(task.Wait(WaitMilliseconds), "task did not complete in time");

            return task.Result;
        }

        internal static Exception Catch(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                return e;
            }

            return null;
        }

        internal static bool WaitUntil(Func<bool> condition, int milliseconds)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);

            while (!condition())
            {
                if (DateTime.UtcNow > deadline)
                {
                    return false;
                }

                Thread.Sleep(1);
            }

            return true;
        }

        internal static Thread CurrentThread => Thread.CurrentThread;

        internal static long ElapsedMilliseconds(DateTime start)
        {
            return (long)(DateTime.UtcNow - start).TotalMilliseconds;
        }

        internal static void Write(string message)
        {
            OutputHelper.WriteLine(message);
        }
    }

    internal sealed class PumpContext : SynchronizationContext
    {
        private readonly object _lock = new object();
        private readonly ArrayList _queue = new ArrayList();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);

        internal int PostCount;
        internal int Started;
        internal int Completed;
        internal readonly ArrayList Errors = new ArrayList();

        public override void Post(SendOrPostCallback d, object state)
        {
            lock (_lock)
            {
                _queue.Add(new Work(d, state));
                PostCount++;
            }

            _wake.Set();
        }

        public override void OperationStarted()
        {
            Interlocked.Increment(ref Started);
        }

        public override void OperationCompleted()
        {
            Interlocked.Increment(ref Completed);
        }

        internal bool Pump(Func<bool> done, int milliseconds)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);

            while (true)
            {
                Work work = null;

                lock (_lock)
                {
                    if (_queue.Count > 0)
                    {
                        work = (Work)_queue[0];
                        _queue.RemoveAt(0);
                    }
                }

                if (work != null)
                {
                    try
                    {
                        work.Callback(work.State);
                    }
                    catch (Exception e)
                    {
                        Errors.Add(e);
                    }

                    continue;
                }

                if (done())
                {
                    return true;
                }

                if (DateTime.UtcNow > deadline)
                {
                    return false;
                }

                _wake.WaitOne(5, false);
            }
        }

        internal TResult Run<TResult>(Func<Task<TResult>> start)
        {
            SynchronizationContext previous = Current;
            SetSynchronizationContext(this);

            try
            {
                Task<TResult> task = start();
                Assert.IsTrue(Pump(() => task.IsCompleted, Support.WaitMilliseconds), "pump timed out");

                return task.Result;
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }

        private sealed class Work
        {
            internal readonly SendOrPostCallback Callback;
            internal readonly object State;

            internal Work(SendOrPostCallback callback, object state)
            {
                Callback = callback;
                State = state;
            }
        }
    }

    internal struct Pair<TFirst, TSecond>
    {
        internal TFirst First;
        internal TSecond Second;

        internal Pair(TFirst first, TSecond second)
        {
            First = first;
            Second = second;
        }
    }

    internal sealed class Box<T>
    {
        internal T Value;

        internal Box(T value)
        {
            Value = value;
        }
    }

    internal struct Point3
    {
        internal int X;
        internal int Y;
        internal int Z;
    }
}
