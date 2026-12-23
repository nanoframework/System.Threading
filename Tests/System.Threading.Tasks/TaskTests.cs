//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

using System.Collections;
using nanoFramework.TestFramework;

namespace System.Threading.Tasks.Tests
{
    [TestClass]
    public class TaskStateTests
    {
        [TestMethod]
        public void CompletedTaskIsCompletedAndCached()
        {
            Task task = Task.CompletedTask;

            Assert.IsTrue(task.IsCompleted);
            Assert.IsTrue(task.IsCompletedSuccessfully);
            Assert.IsFalse(task.IsFaulted);
            Assert.IsFalse(task.IsCanceled);
            Assert.AreEqual((int)TaskStatus.RanToCompletion, (int)task.Status);
            Assert.IsNull(task.Exception);
            Assert.AreSame(Task.CompletedTask, task);
            Assert.IsTrue(task.Wait(0));
        }

        [TestMethod]
        public void FromResultCarriesValue()
        {
            Task<int> task = Task.FromResult(42);

            Assert.IsTrue(task.IsCompletedSuccessfully);
            Assert.AreEqual(42, task.Result);

            Task<string> text = Task.FromResult("abc");
            Assert.AreEqual("abc", text.Result);

            Task<object> nothing = Task.FromResult<object>(null);
            Assert.IsNull(nothing.Result);
        }

        [TestMethod]
        public void FromExceptionIsFaulted()
        {
            InvalidOperationException error = new InvalidOperationException("boom");
            Task task = Task.FromException(error);

            Assert.IsTrue(task.IsCompleted);
            Assert.IsTrue(task.IsFaulted);
            Assert.AreEqual((int)TaskStatus.Faulted, (int)task.Status);
            Assert.AreEqual(1, task.Exception.InnerExceptions.Count);
            Assert.AreSame(error, task.Exception.InnerException);

            Task<int> typed = Task.FromException<int>(error);
            Assert.IsTrue(typed.IsFaulted);

            Assert.IsNotNull(Support.Catch(() => Task.FromException(null)));
        }

        [TestMethod]
        public void FromCanceledIsCanceled()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            Task task = Task.FromCanceled(source.Token);

            Assert.IsTrue(task.IsCanceled);
            Assert.IsTrue(task.IsCompleted);
            Assert.IsFalse(task.IsFaulted);
            Assert.AreEqual((int)TaskStatus.Canceled, (int)task.Status);
            Assert.IsNull(task.Exception);

            Task<int> typed = Task.FromCanceled<int>(source.Token);
            Assert.IsTrue(typed.IsCanceled);

            Exception notCanceled = Support.Catch(() => Task.FromCanceled(new CancellationTokenSource().Token));
            Assert.IsInstanceOfType(notCanceled, typeof(ArgumentOutOfRangeException));
        }

        [TestMethod]
        public void CompletionSourceStatusAndResult()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();

            Assert.AreEqual((int)TaskStatus.WaitingForActivation, (int)source.Task.Status);
            Assert.IsFalse(source.Task.IsCompleted);
            Assert.IsFalse(source.Task.Wait(0));

            Assert.IsTrue(source.TrySetResult(7));
            Assert.IsFalse(source.TrySetResult(8));
            Assert.IsFalse(source.TrySetException(new Exception()));
            Assert.IsFalse(source.TrySetCanceled());

            Assert.IsTrue(source.Task.IsCompletedSuccessfully);
            Assert.AreEqual(7, source.Task.Result);

            Assert.IsInstanceOfType(Support.Catch(() => source.SetResult(9)), typeof(InvalidOperationException));
            Assert.IsInstanceOfType(Support.Catch(() => source.SetException(new Exception())), typeof(InvalidOperationException));
            Assert.IsInstanceOfType(Support.Catch(() => source.SetCanceled()), typeof(InvalidOperationException));
        }

        [TestMethod]
        public void CompletionSourceFaultAndCancel()
        {
            TaskCompletionSource<string> faulted = new TaskCompletionSource<string>();
            faulted.SetException(new FormatException("bad"));

            Assert.IsTrue(faulted.Task.IsFaulted);
            Assert.IsInstanceOfType(faulted.Task.Exception.InnerException, typeof(FormatException));

            TaskCompletionSource<string> several = new TaskCompletionSource<string>();
            several.SetException(new Exception[] { new ArgumentException("a"), new FormatException("b") });

            Assert.AreEqual(2, several.Task.Exception.InnerExceptions.Count);
            Assert.IsInstanceOfType(several.Task.Exception.InnerExceptions[1], typeof(FormatException));

            TaskCompletionSource<string> canceled = new TaskCompletionSource<string>();
            canceled.SetCanceled();

            Assert.IsTrue(canceled.Task.IsCanceled);
            Assert.AreEqual((int)TaskStatus.Canceled, (int)canceled.Task.Status);

            TaskCompletionSource<string> bad = new TaskCompletionSource<string>();
            Assert.IsInstanceOfType(Support.Catch(() => bad.SetException((Exception)null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => bad.TrySetException(new Exception[0])), typeof(ArgumentException));
            Assert.IsFalse(bad.Task.IsCompleted);
        }

        [TestMethod]
        public void NonGenericCompletionSource()
        {
            TaskCompletionSource source = new TaskCompletionSource();

            Assert.IsFalse(source.Task.IsCompleted);
            source.SetResult();
            Assert.IsTrue(source.Task.IsCompletedSuccessfully);
            Assert.IsFalse(source.TrySetResult());

            TaskCompletionSource failing = new TaskCompletionSource();
            failing.SetException(new NotSupportedException());
            Assert.IsTrue(failing.Task.IsFaulted);
        }

        [TestMethod]
        public void NewTaskIsCreatedUntilStarted()
        {
            int ran = 0;
            Task task = new Task(() => Interlocked.Increment(ref ran));

            Assert.AreEqual((int)TaskStatus.Created, (int)task.Status);
            Thread.Sleep(20);
            Assert.AreEqual(0, ran);

            task.Start();
            Support.Done(task);

            Assert.AreEqual(1, ran);
            Assert.AreEqual((int)TaskStatus.RanToCompletion, (int)task.Status);
            Assert.IsInstanceOfType(Support.Catch(() => task.Start()), typeof(InvalidOperationException));
        }

        [TestMethod]
        public void StartOnPromiseTaskThrows()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();

            Assert.IsInstanceOfType(Support.Catch(() => source.Task.Start()), typeof(InvalidOperationException));
        }

        [TestMethod]
        public void ConstructorArgumentChecks()
        {
            Assert.IsInstanceOfType(Support.Catch(() => new Task((Action)null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => new Task<int>((Func<int>)null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => Task.Run((Action)null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => Task.Run((Func<int>)null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => Task.Run((Func<Task>)null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => Task.Run((Func<Task<int>>)null)), typeof(ArgumentNullException));
        }

        [TestMethod]
        public void TaskWithCanceledTokenIsCanceledImmediately()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            Task task = new Task(() => { }, source.Token);

            Assert.IsTrue(task.IsCanceled);
            Assert.IsInstanceOfType(Support.Catch(() => task.Start()), typeof(InvalidOperationException));
        }

        [TestMethod]
        public void TokenCancelsTaskBeforeStart()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            int ran = 0;
            Task task = new Task(() => Interlocked.Increment(ref ran), source.Token);

            Assert.AreEqual((int)TaskStatus.Created, (int)task.Status);
            source.Cancel();

            Assert.IsTrue(task.IsCanceled);
            Assert.AreEqual(0, ran);
        }
    }

    [TestClass]
    public class TaskWaitTests
    {
        [TestMethod]
        public void WaitTimeoutReturnsFalse()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            DateTime start = DateTime.UtcNow;

            Assert.IsFalse(source.Task.Wait(60));
            Assert.IsTrue(Support.ElapsedMilliseconds(start) >= 50);
            Assert.IsFalse(source.Task.Wait(TimeSpan.FromMilliseconds(10)));
        }

        [TestMethod]
        public void WaitArgumentChecks()
        {
            Task task = Task.CompletedTask;

            Assert.IsInstanceOfType(Support.Catch(() => task.Wait(-2)), typeof(ArgumentOutOfRangeException));
            Assert.IsInstanceOfType(Support.Catch(() => task.Wait(TimeSpan.FromMilliseconds(-2))), typeof(ArgumentOutOfRangeException));
            Assert.IsTrue(task.Wait(-1));
        }

        [TestMethod]
        public void WaitReleasedByCompletionFromAnotherThread()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();

            new Thread(() =>
            {
                Thread.Sleep(30);
                source.SetResult(5);
            }).Start();

            Assert.IsTrue(source.Task.Wait(Support.WaitMilliseconds));
            Assert.AreEqual(5, source.Task.Result);
        }

        [TestMethod]
        public void ResultBlocksUntilCompleted()
        {
            TaskCompletionSource<string> source = new TaskCompletionSource<string>();

            new Thread(() =>
            {
                Thread.Sleep(30);
                source.SetResult("late");
            }).Start();

            Assert.AreEqual("late", source.Task.Result);
        }

        [TestMethod]
        public void WaitOnFaultedThrowsAggregate()
        {
            Task task = Task.FromException(new InvalidOperationException("bad"));

            Exception caught = Support.Catch(() => task.Wait(Support.WaitMilliseconds));

            Assert.IsInstanceOfType(caught, typeof(AggregateException));
            AggregateException aggregate = (AggregateException)caught;
            Assert.AreEqual(1, aggregate.InnerExceptions.Count);
            Assert.IsInstanceOfType(aggregate.InnerException, typeof(InvalidOperationException));
            Assert.AreEqual("bad", aggregate.InnerException.Message);
        }

        [TestMethod]
        public void ResultOnFaultedThrowsAggregate()
        {
            Task<int> task = Task.FromException<int>(new FormatException("fmt"));

            Exception caught = Support.Catch(() => { int value = task.Result; Assert.AreEqual(0, value); });

            Assert.IsInstanceOfType(caught, typeof(AggregateException));
            Assert.IsInstanceOfType(((AggregateException)caught).InnerException, typeof(FormatException));
        }

        [TestMethod]
        public void WaitOnCanceledThrowsAggregateWithTaskCanceled()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            source.SetCanceled();

            Exception caught = Support.Catch(() => source.Task.Wait(Support.WaitMilliseconds));

            Assert.IsInstanceOfType(caught, typeof(AggregateException));
            AggregateException aggregate = (AggregateException)caught;
            Assert.AreEqual(1, aggregate.InnerExceptions.Count);
            Assert.IsInstanceOfType(aggregate.InnerException, typeof(TaskCanceledException));
            Assert.AreSame(source.Task, ((TaskCanceledException)aggregate.InnerException).Task);

            Exception viaResult = Support.Catch(() => { int value = source.Task.Result; Assert.AreEqual(0, value); });
            Assert.IsInstanceOfType(viaResult, typeof(AggregateException));
        }

        [TestMethod]
        public void GetResultRethrowsOriginalException()
        {
            InvalidOperationException error = new InvalidOperationException("raw");
            Task<int> faulted = Task.FromException<int>(error);

            Exception caught = Support.Catch(() => { int value = faulted.GetAwaiter().GetResult(); Assert.AreEqual(0, value); });
            Assert.AreSame(error, caught);

            Exception again = Support.Catch(() => faulted.GetAwaiter().GetResult());
            Assert.AreSame(error, again);

            Task<int> canceled = Task.FromCanceled<int>(CanceledToken());
            Exception cancel = Support.Catch(() => canceled.GetAwaiter().GetResult());
            Assert.IsInstanceOfType(cancel, typeof(TaskCanceledException));
        }

        [TestMethod]
        public void GetResultBlocksUntilCompleted()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();

            new Thread(() =>
            {
                Thread.Sleep(30);
                source.SetResult(11);
            }).Start();

            Assert.AreEqual(11, source.Task.GetAwaiter().GetResult());
        }

        [TestMethod]
        public void WaitObservesCancellationToken()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            CancellationTokenSource cancel = new CancellationTokenSource();

            new Thread(() =>
            {
                Thread.Sleep(40);
                cancel.Cancel();
            }).Start();

            Exception caught = Support.Catch(() => source.Task.Wait(cancel.Token));

            Assert.IsInstanceOfType(caught, typeof(OperationCanceledException));
            Assert.IsFalse(source.Task.IsCompleted);
        }

        [TestMethod]
        public void WaitWithTokenCompletesWhenTaskCompletes()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            CancellationTokenSource cancel = new CancellationTokenSource();

            new Thread(() =>
            {
                Thread.Sleep(30);
                source.SetResult(1);
            }).Start();

            Assert.IsTrue(source.Task.Wait(Support.WaitMilliseconds, cancel.Token));
            Assert.IsFalse(new TaskCompletionSource<int>().Task.Wait(20, cancel.Token));
        }

        [TestMethod]
        public void WaitWithCanceledTokenThrowsImmediately()
        {
            CancellationTokenSource cancel = new CancellationTokenSource();
            cancel.Cancel();

            Exception caught = Support.Catch(() => new TaskCompletionSource<int>().Task.Wait(cancel.Token));

            Assert.IsInstanceOfType(caught, typeof(OperationCanceledException));
        }

        [TestMethod]
        public void SeveralThreadsCanWaitOnOneTask()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            int released = 0;

            for (int i = 0; i < 4; i++)
            {
                new Thread(() =>
                {
                    source.Task.Wait(Support.WaitMilliseconds);
                    Interlocked.Increment(ref released);
                }).Start();
            }

            Thread.Sleep(30);
            Assert.AreEqual(0, released);

            source.SetResult(1);

            Assert.IsTrue(Support.WaitUntil(() => Interlocked.CompareExchange(ref released, 0, 0) == 4, Support.WaitMilliseconds));
        }

        private static CancellationToken CanceledToken()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            return source.Token;
        }
    }

    [TestClass]
    public class TaskRunTests
    {
        [TestMethod]
        public void RunActionAndFunc()
        {
            int ran = 0;
            Support.Done(Task.Run(() => Interlocked.Increment(ref ran)));
            Assert.AreEqual(1, ran);

            Task<int> value = Task.Run(() => 6 * 7);
            Assert.AreEqual(42, Support.Done(value));

            Task<string> text = Task.Run(() => "pool");
            Assert.AreEqual("pool", Support.Done(text));
        }

        [TestMethod]
        public void RunExecutesOnAnotherThread()
        {
            Thread caller = Support.CurrentThread;
            Task<Thread> task = Task.Run(() => Support.CurrentThread);

            Assert.IsTrue(Support.Done(task) != caller);
        }

        [TestMethod]
        public void RunCapturesException()
        {
            Task task = Task.Run(() => { throw new InvalidOperationException("run"); });

            Assert.IsInstanceOfType(Support.Catch(() => task.Wait(Support.WaitMilliseconds)), typeof(AggregateException));
            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOfType(task.Exception.InnerException, typeof(InvalidOperationException));

            Task<int> typed = Task.Run<int>((Func<int>)(() => { throw new FormatException(); }));
            Assert.IsInstanceOfType(Support.Catch(() => typed.Wait(Support.WaitMilliseconds)), typeof(AggregateException));
            Assert.IsTrue(typed.IsFaulted);
        }

        [TestMethod]
        public void RunUnwrapsTasks()
        {
            Task<int> value = Task.Run(() => Task.FromResult(9));
            Assert.AreEqual(9, Support.Done(value));

            Task<int> delayed = Task.Run(() => Delayed(15, 3));
            Assert.AreEqual(3, Support.Done(delayed));

            Task plain = Task.Run(() => (Task)Task.Delay(15));
            Support.Done(plain);
            Assert.IsTrue(plain.IsCompletedSuccessfully);

            Task faulting = Task.Run(() => Task.FromException(new InvalidOperationException("inner")));
            Assert.IsInstanceOfType(Support.Catch(() => faulting.Wait(Support.WaitMilliseconds)), typeof(AggregateException));
            Assert.IsTrue(faulting.IsFaulted);
            Assert.IsInstanceOfType(faulting.Exception.InnerException, typeof(InvalidOperationException));
        }

        [TestMethod]
        public void RunUnwrapOfNullTaskIsCanceled()
        {
            Task task = Task.Run(() => (Task)null);

            Assert.IsTrue(Support.WaitUntil(() => task.IsCompleted, Support.WaitMilliseconds));
            Assert.IsTrue(task.IsCanceled);
        }

        [TestMethod]
        public void RunWithCanceledTokenDoesNotRun()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();
            int ran = 0;

            Task task = Task.Run(() => Interlocked.Increment(ref ran), source.Token);

            Assert.IsTrue(Support.WaitUntil(() => task.IsCanceled, Support.WaitMilliseconds));
            Thread.Sleep(30);
            Assert.AreEqual(0, ran);

            Task<int> typed = Task.Run(() => 1, source.Token);
            Assert.IsTrue(Support.WaitUntil(() => typed.IsCanceled, Support.WaitMilliseconds));
        }

        [TestMethod]
        public void RunBodyThrowingOwnTokenIsCanceled()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            CancellationToken token = source.Token;
            ManualResetEvent started = new ManualResetEvent(false);

            Task task = Task.Run(() =>
            {
                started.Set();

                while (!token.IsCancellationRequested)
                {
                    Thread.Sleep(1);
                }

                token.ThrowIfCancellationRequested();
            }, token);

            Assert.IsTrue(started.WaitOne(Support.WaitMilliseconds, false));
            source.Cancel();

            Assert.IsTrue(Support.WaitUntil(() => task.IsCompleted, Support.WaitMilliseconds));
            Assert.IsTrue(task.IsCanceled);
        }

        [TestMethod]
        public void RunBodyThrowingForeignCancellationIsFaulted()
        {
            Task task = Task.Run((Action)(() => { throw new OperationCanceledException(); }));

            Assert.IsTrue(Support.WaitUntil(() => task.IsCompleted, Support.WaitMilliseconds));
            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOfType(task.Exception.InnerException, typeof(OperationCanceledException));
        }

        [TestMethod]
        public void RunFuncOfTaskThrowingCancellationIsCanceled()
        {
            Task task = Task.Run((Func<Task>)(() => { throw new OperationCanceledException(); }));

            Assert.IsTrue(Support.WaitUntil(() => task.IsCompleted, Support.WaitMilliseconds));
            Assert.IsTrue(task.IsCanceled);
        }

        [TestMethod]
        public void ManyTasksAllRun()
        {
            int sum = 0;
            Task[] tasks = new Task[100];

            for (int i = 0; i < tasks.Length; i++)
            {
                int value = i;
                tasks[i] = Task.Run(() => Interlocked.Increment(ref sum));
            }

            Support.Done(Task.WhenAll(tasks));
            Assert.AreEqual(100, sum);
        }

        private static async Task<int> Delayed(int milliseconds, int value)
        {
            await Task.Delay(milliseconds);

            return value;
        }
    }

    [TestClass]
    public class TaskContinuationTests
    {
        [TestMethod]
        public void ContinueWithActionRunsAfterCompletion()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            int seen = -1;

            Task next = source.Task.ContinueWith(t => seen = t.Result);

            Thread.Sleep(20);
            Assert.AreEqual(-1, seen);
            Assert.IsFalse(next.IsCompleted);

            source.SetResult(4);
            Support.Done(next);

            Assert.AreEqual(4, seen);
            Assert.IsTrue(next.IsCompletedSuccessfully);
        }

        [TestMethod]
        public void ContinueWithFuncProducesResult()
        {
            Task<int> source = Task.Run(() => 20);

            Task<string> next = source.ContinueWith(t => "v" + t.Result);

            Assert.AreEqual("v20", Support.Done(next));

            Task<int> fromPlain = Task.Run(() => { }).ContinueWith(t => 5);
            Assert.AreEqual(5, Support.Done(fromPlain));
        }

        [TestMethod]
        public void ContinueWithRunsOnFaultedAntecedent()
        {
            Task failed = Task.FromException(new InvalidOperationException("x"));
            bool sawFault = false;

            Task next = failed.ContinueWith(t => sawFault = t.IsFaulted);
            Support.Done(next);

            Assert.IsTrue(sawFault);
            Assert.IsTrue(next.IsCompletedSuccessfully);
        }

        [TestMethod]
        public void ContinueWithExceptionFaultsContinuation()
        {
            Task next = Task.CompletedTask.ContinueWith(t => { throw new FormatException("c"); });

            Assert.IsInstanceOfType(Support.Catch(() => next.Wait(Support.WaitMilliseconds)), typeof(AggregateException));
            Assert.IsTrue(next.IsFaulted);
            Assert.IsInstanceOfType(next.Exception.InnerException, typeof(FormatException));
        }

        [TestMethod]
        public void ContinueWithArgumentCheck()
        {
            Assert.IsInstanceOfType(Support.Catch(() => Task.CompletedTask.ContinueWith((Action<Task>)null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => Task.FromResult(1).ContinueWith((Func<Task<int>, int>)null)), typeof(ArgumentNullException));
        }

        [TestMethod]
        public void ChainedContinuationsRunInOrder()
        {
            string trace = string.Empty;
            object gate = new object();

            Task last = Task.Run(() => Append(ref trace, gate, "a"))
                .ContinueWith(t => Append(ref trace, gate, "b"))
                .ContinueWith(t => Append(ref trace, gate, "c"));

            Support.Done(last);
            Assert.AreEqual("abc", trace);
        }

        [TestMethod]
        public void SeveralContinuationsOnOneTaskAllRun()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            int ran = 0;
            Task[] next = new Task[6];

            for (int i = 0; i < next.Length; i++)
            {
                next[i] = source.Task.ContinueWith(t => Interlocked.Increment(ref ran));
            }

            source.SetResult(1);
            Support.Done(Task.WhenAll(next));

            Assert.AreEqual(6, ran);
        }

        [TestMethod]
        public void ContinuationAddedAfterCompletionRuns()
        {
            Task<int> done = Task.FromResult(3);
            Task<int> next = done.ContinueWith(t => t.Result + 1);

            Assert.AreEqual(4, Support.Done(next));
        }

        private static void Append(ref string trace, object gate, string value)
        {
            lock (gate)
            {
                trace += value;
            }
        }
    }

    [TestClass]
    public class TaskCombinatorTests
    {
        [TestMethod]
        public void WhenAllCollectsResultsInOrder()
        {
            TaskCompletionSource<int> a = new TaskCompletionSource<int>();
            TaskCompletionSource<int> b = new TaskCompletionSource<int>();
            Task<int[]> all = Task.WhenAll(a.Task, b.Task);

            Assert.IsFalse(all.IsCompleted);
            b.SetResult(2);
            Assert.IsFalse(all.IsCompleted);
            a.SetResult(1);

            int[] results = Support.Done(all);
            Assert.AreEqual(2, results.Length);
            Assert.AreEqual(1, results[0]);
            Assert.AreEqual(2, results[1]);
        }

        [TestMethod]
        public void WhenAllEnumerableOverloads()
        {
            ArrayList list = new ArrayList();
            Task<int>[] tasks = new Task<int>[] { Task.FromResult(1), Task.FromResult(2), Task.FromResult(3) };
            Task<int[]> all = Task.WhenAll((System.Collections.Generic.IEnumerable<Task<int>>)tasks);

            Assert.AreEqual(3, Support.Done(all).Length);

            Task plain = Task.WhenAll((System.Collections.Generic.IEnumerable<Task>)new Task[] { Task.CompletedTask, Task.FromResult(1) });
            Support.Done(plain);
            Assert.IsTrue(list.Count == 0);
        }

        [TestMethod]
        public void WhenAllEmptyCompletesImmediately()
        {
            Task none = Task.WhenAll(new Task[0]);
            Assert.IsTrue(none.IsCompletedSuccessfully);

            Task<int[]> typed = Task.WhenAll(new Task<int>[0]);
            Assert.IsTrue(typed.IsCompletedSuccessfully);
            Assert.AreEqual(0, typed.Result.Length);
        }

        [TestMethod]
        public void WhenAllArgumentChecks()
        {
            Assert.IsInstanceOfType(Support.Catch(() => Task.WhenAll((Task[])null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => Task.WhenAll(new Task[] { null })), typeof(ArgumentException));
            Assert.IsInstanceOfType(Support.Catch(() => Task.WhenAny(new Task[0])), typeof(ArgumentException));
        }

        [TestMethod]
        public void WhenAllAggregatesFaults()
        {
            TaskCompletionSource<int> ok = new TaskCompletionSource<int>();
            Task faulted1 = Task.FromException(new InvalidOperationException("one"));
            Task faulted2 = Task.FromException(new FormatException("two"));
            Task all = Task.WhenAll(faulted1, ok.Task, faulted2);

            Assert.IsFalse(all.IsCompleted);
            ok.SetResult(1);

            Assert.IsTrue(all.IsFaulted);
            Assert.AreEqual(2, all.Exception.InnerExceptions.Count);
            Assert.IsInstanceOfType(all.Exception.InnerExceptions[0], typeof(InvalidOperationException));
            Assert.IsInstanceOfType(all.Exception.InnerExceptions[1], typeof(FormatException));
        }

        [TestMethod]
        public void WhenAllWithOnlyCancellationIsCanceled()
        {
            TaskCompletionSource<int> canceled = new TaskCompletionSource<int>();
            canceled.SetCanceled();

            Task all = Task.WhenAll(Task.CompletedTask, canceled.Task);

            Assert.IsTrue(all.IsCanceled);

            Task mixed = Task.WhenAll(canceled.Task, Task.FromException(new Exception("f")));
            Assert.IsTrue(mixed.IsFaulted);
        }

        [TestMethod]
        public void WhenAnyReturnsFirstCompleted()
        {
            TaskCompletionSource<int> slow = new TaskCompletionSource<int>();
            TaskCompletionSource<int> fast = new TaskCompletionSource<int>();
            Task<Task<int>> any = Task.WhenAny(slow.Task, fast.Task);

            Assert.IsFalse(any.IsCompleted);
            fast.SetResult(2);
            slow.SetResult(1);

            Task<int> winner = Support.Done(any);
            Assert.AreSame(fast.Task, winner);
            Assert.AreEqual(2, winner.Result);
        }

        [TestMethod]
        public void WhenAnyOfCompletedAndPending()
        {
            Task pending = new TaskCompletionSource<int>().Task;
            Task done = Task.CompletedTask;

            Task winner = Support.Done(Task.WhenAny(pending, done));

            Assert.AreSame(done, winner);
        }

        [TestMethod]
        public void WhenAnyDoesNotPropagateFault()
        {
            Task faulted = Task.FromException(new Exception("f"));
            Task<Task> any = Task.WhenAny(faulted, new TaskCompletionSource<int>().Task);

            Assert.IsTrue(any.IsCompletedSuccessfully);
            Assert.IsTrue(any.Result.IsFaulted);
        }

        [TestMethod]
        public void WhenAnyEnumerable()
        {
            Task<Task> any = Task.WhenAny((System.Collections.Generic.IEnumerable<Task>)new Task[] { Task.CompletedTask });
            Assert.IsTrue(any.IsCompletedSuccessfully);

            Task<Task<int>> typed = Task.WhenAny((System.Collections.Generic.IEnumerable<Task<int>>)new Task<int>[] { Task.FromResult(5) });
            Assert.AreEqual(5, typed.Result.Result);
        }
    }

    [TestClass]
    public class TaskDelayTests
    {
        [TestMethod]
        public void DelayCompletesAfterInterval()
        {
            DateTime start = DateTime.UtcNow;
            Task delay = Task.Delay(60);

            Assert.IsFalse(delay.IsCompleted);
            Support.Done(delay);

            Assert.IsTrue(delay.IsCompletedSuccessfully);
            Assert.IsTrue(Support.ElapsedMilliseconds(start) >= 50);
        }

        [TestMethod]
        public void DelayTimeSpanOverload()
        {
            Task delay = Task.Delay(TimeSpan.FromMilliseconds(30));

            Support.Done(delay);
            Assert.IsTrue(delay.IsCompletedSuccessfully);
        }

        [TestMethod]
        public void DelayZeroIsCompleted()
        {
            Assert.IsTrue(Task.Delay(0).IsCompleted);
            Assert.IsTrue(Task.Delay(TimeSpan.Zero).IsCompleted);
        }

        [TestMethod]
        public void DelayArgumentChecks()
        {
            Assert.IsInstanceOfType(Support.Catch(() => Task.Delay(-2)), typeof(ArgumentOutOfRangeException));
            Assert.IsInstanceOfType(Support.Catch(() => Task.Delay(TimeSpan.FromMilliseconds(-5))), typeof(ArgumentOutOfRangeException));
        }

        [TestMethod]
        public void DelaysCompleteInDueOrder()
        {
            string order = string.Empty;
            object gate = new object();

            Task slow = Task.Delay(400).ContinueWith(t => Append(ref order, gate, "3"));
            Task fast = Task.Delay(30).ContinueWith(t => Append(ref order, gate, "1"));
            Task middle = Task.Delay(200).ContinueWith(t => Append(ref order, gate, "2"));

            Support.Done(Task.WhenAll(slow, fast, middle));

            Assert.AreEqual("123", order);
        }

        [TestMethod]
        public void DelayCanBeCanceled()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            Task delay = Task.Delay(Support.WaitMilliseconds, source.Token);

            Assert.IsFalse(delay.IsCompleted);
            source.Cancel();

            Assert.IsTrue(Support.WaitUntil(() => delay.IsCompleted, Support.WaitMilliseconds));
            Assert.IsTrue(delay.IsCanceled);
        }

        [TestMethod]
        public void DelayWithCanceledTokenIsCanceledImmediately()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            Assert.IsTrue(Task.Delay(100, source.Token).IsCanceled);
            Assert.IsTrue(Task.Delay(0, source.Token).IsCanceled);
        }

        [TestMethod]
        public void InfiniteDelayEndsOnlyByCancellation()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            Task delay = Task.Delay(Timeout.Infinite, source.Token);

            Thread.Sleep(30);
            Assert.IsFalse(delay.IsCompleted);

            source.Cancel();
            Assert.IsTrue(Support.WaitUntil(() => delay.IsCanceled, Support.WaitMilliseconds));
        }

        [TestMethod]
        public void DelayDoesNotHoldAThread()
        {
            int before = ThreadPool.ThreadCount;
            Task[] delays = new Task[50];

            for (int i = 0; i < delays.Length; i++)
            {
                delays[i] = Task.Delay(100 + i);
            }

            Assert.IsTrue(ThreadPool.ThreadCount <= before + 2);
            Support.Done(Task.WhenAll(delays));
        }

        [TestMethod]
        public void DelayCompletionKeepsWorkingAcrossGarbageCollections()
        {
            Task delay = Task.Delay(80);
            GC.Collect();
            Thread.Sleep(20);
            GC.Collect();

            Support.Done(delay);
            Assert.IsTrue(delay.IsCompletedSuccessfully);
        }

        private static void Append(ref string order, object gate, string value)
        {
            lock (gate)
            {
                order += value;
            }
        }
    }

    [TestClass]
    public class AggregateExceptionTests
    {
        [TestMethod]
        public void DefaultMessage()
        {
            Assert.AreEqual("One or more errors occurred.", new AggregateException().Message);
            Assert.AreEqual(0, new AggregateException().InnerExceptions.Count);
            Assert.AreEqual("custom", new AggregateException("custom").Message);
        }

        [TestMethod]
        public void MessageListsInnerMessages()
        {
            AggregateException one = new AggregateException(new Exception("a"));
            Assert.AreEqual("One or more errors occurred. (a)", one.Message);

            AggregateException two = new AggregateException(new Exception("a"), new Exception("b"));
            Assert.AreEqual("One or more errors occurred. (a) (b)", two.Message);

            AggregateException custom = new AggregateException("hello", new Exception("a"));
            Assert.AreEqual("hello (a)", custom.Message);
        }

        [TestMethod]
        public void InnerExceptionIsFirst()
        {
            Exception first = new ArgumentException("first");
            AggregateException aggregate = new AggregateException(first, new Exception("second"));

            Assert.AreSame(first, aggregate.InnerException);
            Assert.AreSame(first, aggregate.InnerExceptions[0]);
            Assert.AreEqual(2, aggregate.InnerExceptions.Count);
            Assert.IsTrue(aggregate.InnerExceptions.Contains(first));
        }

        [TestMethod]
        public void ConstructorArgumentChecks()
        {
            Assert.IsInstanceOfType(Support.Catch(() => new AggregateException((System.Collections.Generic.IEnumerable<Exception>)null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => new AggregateException(new Exception[] { null })), typeof(ArgumentException));
            Assert.IsInstanceOfType(Support.Catch(() => new AggregateException("m", (Exception)null)), typeof(ArgumentException));
        }

        [TestMethod]
        public void EnumeratesInnerExceptions()
        {
            AggregateException aggregate = new AggregateException(new Exception("a"), new Exception("b"), new Exception("c"));
            string joined = string.Empty;

            foreach (Exception inner in aggregate.InnerExceptions)
            {
                joined += inner.Message;
            }

            Assert.AreEqual("abc", joined);
        }

        [TestMethod]
        public void FlattenMergesNestedAggregates()
        {
            Exception a = new Exception("a");
            Exception b = new Exception("b");
            Exception c = new Exception("c");
            AggregateException nested = new AggregateException(a, new AggregateException(b, new AggregateException(c)));

            AggregateException flat = nested.Flatten();

            Assert.AreEqual(3, flat.InnerExceptions.Count);
            Assert.AreSame(a, flat.InnerExceptions[0]);
            Assert.AreSame(b, flat.InnerExceptions[1]);
            Assert.AreSame(c, flat.InnerExceptions[2]);
        }

        [TestMethod]
        public void HandleThrowsOnlyUnhandled()
        {
            Exception keep = new FormatException("keep");
            AggregateException aggregate = new AggregateException(new ArgumentException("drop"), keep);

            AggregateException thrown = (AggregateException)Support.Catch(() => aggregate.Handle(e => e is ArgumentException));

            Assert.IsNotNull(thrown);
            Assert.AreEqual(1, thrown.InnerExceptions.Count);
            Assert.AreSame(keep, thrown.InnerExceptions[0]);

            Assert.IsNull(Support.Catch(() => aggregate.Handle(e => true)));
            Assert.IsInstanceOfType(Support.Catch(() => aggregate.Handle(null)), typeof(ArgumentNullException));
        }

        [TestMethod]
        public void GetBaseExceptionWalksSingleChain()
        {
            Exception root = new Exception("root");
            AggregateException chain = new AggregateException(new AggregateException(root));

            Assert.AreSame(root, chain.GetBaseException());

            AggregateException several = new AggregateException(new Exception("a"), new Exception("b"));
            Assert.AreSame(several, several.GetBaseException());
        }
    }
}
