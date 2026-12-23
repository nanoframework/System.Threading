//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

using nanoFramework.TestFramework;

namespace System.Threading.Tasks.Tests
{
    [TestClass]
    public class CancellationTokenRetentionTests
    {
        private static CancellationToken Canceled(out CancellationTokenSource source)
        {
            source = new CancellationTokenSource();
            source.Cancel();

            return source.Token;
        }

        private static void AssertCanceledWith(Exception caught, CancellationToken token)
        {
            OperationCanceledException canceled = caught as OperationCanceledException;

            Assert.IsNotNull(canceled);
            Assert.IsTrue(canceled.CancellationToken.Equals(token));
        }

        [TestMethod]
        public void FromCanceledKeepsToken()
        {
            CancellationTokenSource source;
            CancellationToken token = Canceled(out source);

            AssertCanceledWith(Support.Catch(() => Task.FromCanceled(token).GetAwaiter().GetResult()), token);
            AssertCanceledWith(Support.Catch(() => Task.FromCanceled<int>(token).GetAwaiter().GetResult()), token);
        }

        [TestMethod]
        public void WaitOnCanceledTaskKeepsToken()
        {
            CancellationTokenSource source;
            CancellationToken token = Canceled(out source);

            AggregateException aggregate = Support.Catch(() => Task.FromCanceled(token).Wait(Support.WaitMilliseconds)) as AggregateException;

            Assert.IsNotNull(aggregate);
            AssertCanceledWith(aggregate.InnerExceptions[0], token);
        }

        [TestMethod]
        public void CanceledBeforeStartKeepsToken()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            Task task = new Task(() => { }, source.Token);

            source.Cancel();

            Assert.IsTrue(task.IsCanceled);
            AssertCanceledWith(Support.Catch(() => task.GetAwaiter().GetResult()), source.Token);
        }

        [TestMethod]
        public void SetCanceledKeepsToken()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            TaskCompletionSource<int> typed = new TaskCompletionSource<int>();
            typed.SetCanceled(source.Token);
            AssertCanceledWith(Support.Catch(() => typed.Task.GetAwaiter().GetResult()), source.Token);

            TaskCompletionSource untyped = new TaskCompletionSource();
            Assert.IsTrue(untyped.TrySetCanceled(source.Token));
            AssertCanceledWith(Support.Catch(() => untyped.Task.GetAwaiter().GetResult()), source.Token);
        }

        [TestMethod]
        public void DelayCanceledAfterRegistrationKeepsToken()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            Task delay = Task.Delay(Timeout.Infinite, source.Token);

            source.Cancel();

            Assert.IsTrue(Support.WaitUntil(() => delay.IsCompleted, Support.WaitMilliseconds));
            Assert.IsTrue(delay.IsCanceled);
            AssertCanceledWith(Support.Catch(() => delay.GetAwaiter().GetResult()), source.Token);
        }

        [TestMethod]
        public void WhenAllKeepsCanceledInputToken()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            TaskCompletionSource<int> canceled = new TaskCompletionSource<int>();
            canceled.SetCanceled(source.Token);

            Task all = Task.WhenAll((Task)canceled.Task, Task.CompletedTask);
            Task<int[]> typed = Task.WhenAll(canceled.Task, Task.FromResult(1));

            Assert.IsTrue(all.IsCanceled);
            Assert.IsTrue(typed.IsCanceled);
            AssertCanceledWith(Support.Catch(() => all.GetAwaiter().GetResult()), source.Token);
            AssertCanceledWith(Support.Catch(() => typed.GetAwaiter().GetResult()), source.Token);
        }

        [TestMethod]
        public void RunWithTokenCanceledConcurrentlyNeverThrows()
        {
            for (int round = 0; round < 100; round++)
            {
                CancellationTokenSource source = new CancellationTokenSource();
                ManualResetEvent go = new ManualResetEvent(false);
                Thread canceler = new Thread(() =>
                {
                    go.WaitOne(Support.WaitMilliseconds, false);
                    source.Cancel();
                });

                canceler.Start();
                go.Set();

                Task task = null;
                Task<int> typed = null;
                Task unwrapped = null;
                Task<int> unwrappedTyped = null;

                Assert.IsNull(Support.Catch(() => task = Task.Run(() => { }, source.Token)));
                Assert.IsNull(Support.Catch(() => typed = Task.Run(() => 1, source.Token)));
                Assert.IsNull(Support.Catch(() => unwrapped = Task.Run(() => Task.CompletedTask, source.Token)));
                Assert.IsNull(Support.Catch(() => unwrappedTyped = Task.Run(() => Task.FromResult(1), source.Token)));

                Assert.IsTrue(canceler.Join(Support.WaitMilliseconds));
                Assert.IsTrue(Support.WaitUntil(() => task.IsCompleted && typed.IsCompleted && unwrapped.IsCompleted && unwrappedTyped.IsCompleted, Support.WaitMilliseconds));
            }
        }

        [TestMethod]
        public void RegisterRacingCancelRunsEachCallbackOnce()
        {
            for (int round = 0; round < 100; round++)
            {
                CancellationTokenSource source = new CancellationTokenSource();
                ManualResetEvent go = new ManualResetEvent(false);
                int[] runs = new int[8];
                Thread[] threads = new Thread[runs.Length + 1];

                for (int i = 0; i < runs.Length; i++)
                {
                    int slot = i;

                    threads[i] = new Thread(() =>
                    {
                        go.WaitOne(Support.WaitMilliseconds, false);
                        source.Token.Register(() => Interlocked.Increment(ref runs[slot]));
                    });
                }

                threads[runs.Length] = new Thread(() =>
                {
                    go.WaitOne(Support.WaitMilliseconds, false);
                    source.Cancel();
                });

                for (int i = 0; i < threads.Length; i++)
                {
                    threads[i].Start();
                }

                go.Set();

                for (int i = 0; i < threads.Length; i++)
                {
                    Assert.IsTrue(threads[i].Join(Support.WaitMilliseconds));
                }

                for (int i = 0; i < runs.Length; i++)
                {
                    Assert.AreEqual(1, runs[i]);
                }
            }
        }

#if !DOTNET_RUNTIME
        [TestMethod]
        public void RegisteringAfterCancelDoesNotRetainCallbacks()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            GC.Collect();
            long before = GC.GetTotalMemory(false);
            int ran = 0;

            for (int i = 0; i < 2000; i++)
            {
                byte[] payload = new byte[64];
                source.Token.Register(() => ran += payload.Length);
            }

            GC.Collect();
            long after = GC.GetTotalMemory(false);

            Assert.AreEqual(2000 * 64, ran);
            Assert.IsTrue(after - before < 40 * 1024);
        }
#endif

        [TestMethod]
        public void FlattenKeepsOriginalMessage()
        {
            AggregateException outer = new AggregateException("outer", new Exception("a"));
            AggregateException flat = outer.Flatten();

            Assert.AreEqual(outer.Message, flat.Message);
            Assert.AreEqual(flat.Message, flat.Flatten().Message);
        }

#if !DOTNET_RUNTIME
        [TestMethod]
        public void PoolWorkItemsDoNotInheritSynchronizationContext()
        {
            int workers;
            int ports;

            ThreadPool.GetMaxThreads(out workers, out ports);
            Assert.IsTrue(ThreadPool.SetMaxThreads(1, 0));

            try
            {
                SynchronizationContextIsolation();
            }
            finally
            {
                ThreadPool.SetMaxThreads(workers, ports);
            }
        }
#endif

        private static void SynchronizationContextIsolation()
        {
            for (int round = 0; round < 10; round++)
            {
                ManualResetEvent first = new ManualResetEvent(false);
                ManualResetEvent second = new ManualResetEvent(false);
                SynchronizationContext seen = new SynchronizationContext();

                ThreadPool.QueueUserWorkItem(_ =>
                {
                    SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
                    first.Set();
                });

                Assert.IsTrue(first.WaitOne(Support.WaitMilliseconds, false));

                ThreadPool.QueueUserWorkItem(_ =>
                {
                    seen = SynchronizationContext.Current;
                    second.Set();
                });

                Assert.IsTrue(second.WaitOne(Support.WaitMilliseconds, false));
                Assert.IsNull(seen);
            }
        }

        [TestMethod]
        public void ManyWaitersAreAllReleased()
        {
            for (int round = 0; round < 50; round++)
            {
                TaskCompletionSource<int> source = new TaskCompletionSource<int>();
                int released = 0;
                Thread[] waiters = new Thread[4];

                for (int i = 0; i < waiters.Length; i++)
                {
                    waiters[i] = new Thread(() =>
                    {
                        source.Task.Wait(Support.WaitMilliseconds);
                        Interlocked.Increment(ref released);
                    });
                    waiters[i].Start();
                }

                source.SetResult(round);

                for (int i = 0; i < waiters.Length; i++)
                {
                    Assert.IsTrue(waiters[i].Join(Support.WaitMilliseconds));
                }

                Assert.AreEqual(waiters.Length, released);
            }
        }
    }

#if !DOTNET_RUNTIME
    [TestClass]
    public class ThreadPoolLimitTests
    {
        [TestMethod]
        public void AvailableThreadsNeverNegative()
        {
            int workers;
            int ports;

            ThreadPool.GetMaxThreads(out workers, out ports);

            if (workers < 2)
            {
                return;
            }

            ManualResetEvent gate = new ManualResetEvent(false);
            int started = 0;

            try
            {
                for (int i = 0; i < 2; i++)
                {
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        Interlocked.Increment(ref started);
                        gate.WaitOne(Support.WaitMilliseconds, false);
                    });
                }

                Assert.IsTrue(Support.WaitUntil(() => started == 2, Support.WaitMilliseconds));
                Assert.IsTrue(ThreadPool.SetMaxThreads(1, 0));

                int available;
                ThreadPool.GetAvailableThreads(out available, out ports);

                Assert.IsTrue(available >= 0);
            }
            finally
            {
                gate.Set();
                ThreadPool.SetMaxThreads(workers, 0);
            }
        }

        [TestMethod]
        public void MinNeverExceedsMaxUnderRace()
        {
            int maxWorkers;
            int minWorkers;
            int ports;

            ThreadPool.GetMaxThreads(out maxWorkers, out ports);
            ThreadPool.GetMinThreads(out minWorkers, out ports);

            if (maxWorkers < 3)
            {
                return;
            }

            try
            {
                for (int round = 0; round < 200; round++)
                {
                    Assert.IsTrue(ThreadPool.SetMaxThreads(maxWorkers, 0));
                    Assert.IsTrue(ThreadPool.SetMinThreads(0, 0));

                    ManualResetEvent go = new ManualResetEvent(false);
                    Thread setMin = new Thread(() => { go.WaitOne(Support.WaitMilliseconds, false); ThreadPool.SetMinThreads(2, 0); });
                    Thread setMax = new Thread(() => { go.WaitOne(Support.WaitMilliseconds, false); ThreadPool.SetMaxThreads(1, 0); });

                    setMin.Start();
                    setMax.Start();
                    go.Set();

                    Assert.IsTrue(setMin.Join(Support.WaitMilliseconds));
                    Assert.IsTrue(setMax.Join(Support.WaitMilliseconds));

                    int min;
                    int max;
                    ThreadPool.GetMinThreads(out min, out ports);
                    ThreadPool.GetMaxThreads(out max, out ports);

                    Assert.IsTrue(min <= max);
                }
            }
            finally
            {
                ThreadPool.SetMinThreads(0, 0);
                ThreadPool.SetMaxThreads(maxWorkers, 0);
                ThreadPool.SetMinThreads(minWorkers, 0);
            }
        }
    }

    [TestClass]
    public class ReleasedReferenceTests
    {
        private const int Rounds = 100;
        private const int Polls = 2000;
        private const int Allowed = 40 * 1024;

        [TestMethod]
        public void CanceledWhileRunningReleasesTask()
        {
            CancellationTokenSource[] sources = new CancellationTokenSource[Rounds];

            GC.Collect();
            long before = GC.GetTotalMemory(false);

            for (int i = 0; i < Rounds; i++)
            {
                CancellationTokenSource source = new CancellationTokenSource();
                ManualResetEvent started = new ManualResetEvent(false);
                ManualResetEvent release = new ManualResetEvent(false);

                sources[i] = source;

                Task<byte[]> task = Task.Run(() =>
                {
                    started.Set();
                    release.WaitOne(Support.WaitMilliseconds, false);

                    return new byte[8192];
                }, source.Token);

                Assert.IsTrue(started.WaitOne(Support.WaitMilliseconds, false));
                source.Cancel();
                release.Set();

                Assert.AreEqual(8192, Support.Done(task).Length);
            }

            GC.Collect();
            long after = GC.GetTotalMemory(false);

            Support.Write("heap difference after canceling running tasks: " + (after - before));
            Assert.IsTrue(after - before < Rounds * 8192 / 4);
            Assert.AreEqual(Rounds, sources.Length);
        }

        [TestMethod]
        public void WaitWithTokenPollingReleasesContinuations()
        {
            TaskCompletionSource<int> pending = new TaskCompletionSource<int>();
            CancellationTokenSource source = new CancellationTokenSource();

            GC.Collect();
            long before = GC.GetTotalMemory(false);

            for (int i = 0; i < Polls; i++)
            {
                Assert.IsFalse(pending.Task.Wait(0, source.Token));
            }

            GC.Collect();
            long after = GC.GetTotalMemory(false);

            Support.Write("heap difference after " + Polls + " Wait(0, token) polls: " + (after - before));
            Assert.IsTrue(after - before < Allowed);
            Assert.IsFalse(pending.Task.IsCompleted);
        }

        [TestMethod]
        public void WhenAnyPollingReleasesLosingRegistrations()
        {
            TaskCompletionSource<int> pending = new TaskCompletionSource<int>();

            GC.Collect();
            long before = GC.GetTotalMemory(false);

            for (int i = 0; i < Polls; i++)
            {
                Task.WhenAny(pending.Task, Task.CompletedTask);
                Task.WhenAny(pending.Task, Task.FromResult(i));
            }

            GC.Collect();
            long after = GC.GetTotalMemory(false);

            Support.Write("heap difference after " + Polls + " WhenAny polls: " + (after - before));
            Assert.IsTrue(after - before < Allowed);
            Assert.IsFalse(pending.Task.IsCompleted);
        }
    }
#endif
}
