//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

namespace System.Threading
{
    internal static class ThreadPoolDispatcher
    {
        private const int DefaultMaxThreads = 2;
        private const int IdleTimeoutMilliseconds = 5000;

        private static readonly object s_lock = new object();
        private static readonly object s_workAvailable = new object();
        private static readonly ThreadStart s_workerStart = WorkerLoop;

        private static WaitCallback[] s_callbacks = new WaitCallback[8];
        private static object[] s_states = new object[8];
        private static int s_head;
        private static int s_count;

        private static int s_maxThreads = DefaultMaxThreads;
        private static int s_threads;
        private static int s_idle;
        private static long s_completed;

        internal static int MaxThreads => s_maxThreads;

        internal static int ThreadCount => s_threads;

        internal static int BusyThreadCount
        {
            get
            {
                lock (s_lock)
                {
                    return s_threads - s_idle;
                }
            }
        }

        internal static long PendingWorkItemCount => s_count;

        internal static long CompletedWorkItemCount
        {
            get
            {
                lock (s_lock)
                {
                    return s_completed;
                }
            }
        }

        internal static bool TrySetMaxThreads(int maxThreads)
        {
            lock (s_lock)
            {
                s_maxThreads = maxThreads;
                SpawnIfNeeded();
            }

            return true;
        }

        internal static void Enqueue(WaitCallback callback, object state)
        {
            lock (s_lock)
            {
                if (s_count == s_callbacks.Length)
                {
                    Grow();
                }

                int tail = (s_head + s_count) % s_callbacks.Length;
                s_callbacks[tail] = callback;
                s_states[tail] = state;
                s_count++;

                WaitHandle.SignalObject(s_workAvailable);
                SpawnIfNeeded();
            }
        }

        private static void Grow()
        {
            int length = s_callbacks.Length;
            WaitCallback[] callbacks = new WaitCallback[length * 2];
            object[] states = new object[length * 2];

            for (int i = 0; i < s_count; i++)
            {
                int source = (s_head + i) % length;
                callbacks[i] = s_callbacks[source];
                states[i] = s_states[source];
            }

            s_callbacks = callbacks;
            s_states = states;
            s_head = 0;
        }

        private static void SpawnIfNeeded()
        {
            while (s_count > s_idle && s_threads < s_maxThreads)
            {
                s_threads++;
                new Thread(s_workerStart).Start();
            }
        }

        private static void WorkerLoop()
        {
            while (true)
            {
                WaitCallback callback = null;
                object state = null;

                lock (s_lock)
                {
                    if (s_count > 0)
                    {
                        callback = s_callbacks[s_head];
                        state = s_states[s_head];
                        s_callbacks[s_head] = null;
                        s_states[s_head] = null;
                        s_head = (s_head + 1) % s_callbacks.Length;
                        s_count--;
                    }
                    else
                    {
                        s_idle++;
                        WaitHandle.ResetObject(s_workAvailable);
                    }
                }

                if (callback == null)
                {
                    bool signaled = WaitHandle.WaitObject(s_workAvailable, IdleTimeoutMilliseconds);

                    lock (s_lock)
                    {
                        s_idle--;

                        if (!signaled && s_count == 0 && s_threads > 0)
                        {
                            s_threads--;
                            return;
                        }
                    }

                    continue;
                }

                try
                {
                    callback(state);
                }
                catch
                {
                    lock (s_lock)
                    {
                        s_completed++;
                        s_threads--;
                        SpawnIfNeeded();
                    }

                    throw;
                }

                lock (s_lock)
                {
                    s_completed++;
                }
            }
        }
    }
}
