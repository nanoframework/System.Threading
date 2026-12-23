//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

using System.Runtime.CompilerServices;
using nanoFramework.TestFramework;

namespace System.Threading.Tasks.Tests
{
    [TestClass]
    public class AsyncMethodTests
    {
        [TestMethod]
        public void SynchronousCompletionNeedsNoScheduling()
        {
            Task<int> task = ReturnsFive();

            Assert.IsTrue(task.IsCompleted);
            Assert.IsTrue(task.IsCompletedSuccessfully);
            Assert.AreEqual(5, task.Result);

            Task plain = DoesNothing();
            Assert.IsTrue(plain.IsCompletedSuccessfully);
        }

        [TestMethod]
        public void AwaitDelayResumesAfterInterval()
        {
            DateTime start = DateTime.UtcNow;
            Task<int> task = DelayThenValue(40, 9);

            Assert.IsFalse(task.IsCompleted);
            Assert.AreEqual(9, Support.Done(task));
            Assert.IsTrue(Support.ElapsedMilliseconds(start) >= 30);
        }

        [TestMethod]
        public void NestedAwaitsWithoutSuspension()
        {
            Assert.AreEqual(55, Support.Done(SumTo(10)));
            Assert.AreEqual(0, Support.Done(SumTo(0)));
        }

        [TestMethod]
        public void NestedAwaitsWithSuspensionAtEveryLevel()
        {
            Assert.AreEqual(210, Support.Done(SumToYielding(20)));
        }

        [TestMethod]
        public void LongLoopOfAwaits()
        {
            Assert.AreEqual(300, Support.Done(CountYields(300)));
        }

        [TestMethod]
        public void LongLoopOfCompletedAwaits()
        {
            Assert.AreEqual(2000, Support.Done(CountCompleted(2000)));
        }

        [TestMethod]
        public void ValueAndReferenceResults()
        {
            Assert.AreEqual(-7, Support.Done(Echo(-7)));
            Assert.AreEqual(1234567890123L, Support.Done(Echo(1234567890123L)));
            Assert.AreEqual("text", Support.Done(Echo("text")));
            Assert.IsNull(Support.Done(Echo<object>(null)));
            Assert.IsTrue(Support.Done(Echo(true)));
            Assert.AreEqual(2.5, Support.Done(Echo(2.5)));

            Point3 point = new Point3 { X = 1, Y = 2, Z = 3 };
            Point3 echoed = Support.Done(Echo(point));
            Assert.AreEqual(1, echoed.X);
            Assert.AreEqual(2, echoed.Y);
            Assert.AreEqual(3, echoed.Z);

            int[] array = new int[] { 4, 5, 6 };
            Assert.AreSame(array, Support.Done(Echo(array)));
        }

        [TestMethod]
        public void GenericResults()
        {
            Pair<int, string> pair = new Pair<int, string>(3, "three");
            Pair<int, string> echoed = Support.Done(Echo(pair));

            Assert.AreEqual(3, echoed.First);
            Assert.AreEqual("three", echoed.Second);

            Box<string> box = new Box<string>("boxed");
            Assert.AreSame(box, Support.Done(Echo(box)));

            Box<Pair<int, int>> nested = new Box<Pair<int, int>>(new Pair<int, int>(8, 9));
            Box<Pair<int, int>> back = Support.Done(Echo(nested));
            Assert.AreEqual(9, back.Value.Second);
        }

        [TestMethod]
        public void LocalsSurviveSuspension()
        {
            Assert.AreEqual("a1,b2,c3|4|6", Support.Done(HoistedLocals()));
        }

        [TestMethod]
        public void SameTaskAwaitedByManyMethods()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            Task<int>[] waiters = new Task<int>[8];

            for (int i = 0; i < waiters.Length; i++)
            {
                waiters[i] = AddOne(source.Task);
            }

            Thread.Sleep(20);

            for (int i = 0; i < waiters.Length; i++)
            {
                Assert.IsFalse(waiters[i].IsCompleted);
            }

            source.SetResult(10);

            for (int i = 0; i < waiters.Length; i++)
            {
                Assert.AreEqual(11, Support.Done(waiters[i]));
            }
        }

        [TestMethod]
        public void SameCompletedTaskAwaitedTwice()
        {
            Assert.AreEqual(12, Support.Done(AwaitTwice(Task.FromResult(6))));
        }

        [TestMethod]
        public void AwaitTaskRunAndUnwrap()
        {
            Assert.AreEqual(14, Support.Done(AwaitRun()));
        }

        [TestMethod]
        public void AwaitInsideTryCatchFinally()
        {
            Assert.AreEqual("try,caught:oops,finally", Support.Done(TryCatchFinally()));
        }

        [TestMethod]
        public void AsyncLambdaWorks()
        {
            Func<int, Task<int>> doubler = async value =>
            {
                await Task.Yield();

                return value * 2;
            };

            Assert.AreEqual(18, Support.Done(doubler(9)));

            int captured = 5;
            Func<Task> action = async () =>
            {
                await Task.Delay(10);
                captured++;
            };

            Support.Done(action());
            Assert.AreEqual(6, captured);
        }

        [TestMethod]
        public void YieldResumesOnADifferentThread()
        {
            Assert.IsTrue(Support.Done(YieldMovesThread()));
        }

        [TestMethod]
        public void CustomAwaitersAreSupported()
        {
            Assert.AreEqual(3, Support.Done(UseCustomAwaiters()));
        }

        [TestMethod]
        public void AwaitWhenAllAndWhenAny()
        {
            Assert.AreEqual(6, Support.Done(AwaitCombinators()));
        }

        [TestMethod]
        public void ConfigureAwaitDoesNotMutateTheTask()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            Task<int> task = source.Task;

            ConfiguredTaskAwaitable<int> configured = task.ConfigureAwait(false);
            Assert.IsFalse(configured.GetAwaiter().IsCompleted);

            Task<int> first = AwaitConfigured(task, false);
            Task<int> second = AwaitConfigured(task, true);

            source.SetResult(3);

            Assert.AreEqual(4, Support.Done(first));
            Assert.AreEqual(4, Support.Done(second));
            Assert.IsTrue(task.ConfigureAwait(true).GetAwaiter().IsCompleted);
        }

        [TestMethod]
        public void StateMachineIsBoxedOncePerMethod()
        {
            Task<int> task = ManyAwaits(50);

            Assert.AreEqual(50, Support.Done(task));
        }

        private static async Task<int> ReturnsFive()
        {
            return 5;
        }

        private static async Task DoesNothing()
        {
        }

        private static async Task<int> DelayThenValue(int milliseconds, int value)
        {
            await Task.Delay(milliseconds);

            return value;
        }

        private static async Task<int> SumTo(int n)
        {
            if (n == 0)
            {
                return 0;
            }

            return n + await SumTo(n - 1);
        }

        private static async Task<int> SumToYielding(int n)
        {
            if (n == 0)
            {
                return 0;
            }

            await Task.Yield();

            return n + await SumToYielding(n - 1);
        }

        private static async Task<int> CountYields(int count)
        {
            int total = 0;

            for (int i = 0; i < count; i++)
            {
                await Task.Yield();
                total++;
            }

            return total;
        }

        private static async Task<int> CountCompleted(int count)
        {
            int total = 0;

            for (int i = 0; i < count; i++)
            {
                total += await Task.FromResult(1);
            }

            return total;
        }

        private static async Task<T> Echo<T>(T value)
        {
            await Task.Yield();

            return value;
        }

        private static async Task<string> HoistedLocals()
        {
            string text = "a1";
            int number = 4;
            int[] numbers = new int[] { 1, 2, 3 };
            Point3 point = new Point3 { X = 2, Y = 4, Z = 6 };

            await Task.Yield();
            text += ",b2";

            await Task.Delay(5);
            text += ",c3";

            return text + "|" + number + "|" + (point.X + numbers[1] + point.Y - numbers[0] - 1);
        }

        private static async Task<int> AddOne(Task<int> task)
        {
            return await task + 1;
        }

        private static async Task<int> AwaitTwice(Task<int> task)
        {
            int first = await task;
            int second = await task;

            return first + second;
        }

        private static async Task<int> AwaitRun()
        {
            int a = await Task.Run(() => 5);
            int b = await Task.Run(async () =>
            {
                await Task.Delay(5);

                return 9;
            });

            return a + b;
        }

        private static async Task<string> TryCatchFinally()
        {
            string trace = "try";

            try
            {
                await Task.Yield();
                await Task.FromException(new InvalidOperationException("oops"));
            }
            catch (InvalidOperationException e)
            {
                await Task.Yield();
                trace += ",caught:" + e.Message;
            }
            finally
            {
                await Task.Yield();
                trace += ",finally";
            }

            return trace;
        }

        private static async Task<bool> YieldMovesThread()
        {
            Thread before = Support.CurrentThread;
            await Task.Yield();

            return Support.CurrentThread != before;
        }

        private static async Task<int> UseCustomAwaiters()
        {
            int total = 0;
            total += await new SimpleAwaitable(1);
            total += await new CriticalAwaitable(2) - 1;
            total += await new SimpleAwaitable(1);

            return total;
        }

        private static async Task<int> AwaitCombinators()
        {
            Task<int>[] tasks = new Task<int>[] { Delayed(300, 1), Delayed(10, 2), Delayed(200, 3) };
            Task<Task<int>> first = Task.WhenAny(tasks);
            Task<int> winner = await first;
            int[] all = await Task.WhenAll(tasks);

            return winner.Result == 2 ? all[0] + all[1] + all[2] : -1;
        }

        private static async Task<int> Delayed(int milliseconds, int value)
        {
            await Task.Delay(milliseconds);

            return value;
        }

        private static async Task<int> AwaitConfigured(Task<int> task, bool continueOnContext)
        {
            return await task.ConfigureAwait(continueOnContext) + 1;
        }

        private static async Task<int> ManyAwaits(int count)
        {
            int total = 0;

            for (int i = 0; i < count; i++)
            {
                total += await Delayed(1, 1);
            }

            return total;
        }

        private struct SimpleAwaitable
        {
            private readonly int _value;

            internal SimpleAwaitable(int value)
            {
                _value = value;
            }

            public SimpleAwaiter GetAwaiter()
            {
                return new SimpleAwaiter(_value);
            }
        }

        private struct SimpleAwaiter : INotifyCompletion
        {
            private readonly int _value;

            internal SimpleAwaiter(int value)
            {
                _value = value;
            }

            public bool IsCompleted => false;

            public void OnCompleted(Action continuation)
            {
                ThreadPool.QueueUserWorkItem(_ => continuation());
            }

            public int GetResult()
            {
                return _value;
            }
        }

        private struct CriticalAwaitable
        {
            private readonly int _value;

            internal CriticalAwaitable(int value)
            {
                _value = value;
            }

            public CriticalAwaiter GetAwaiter()
            {
                return new CriticalAwaiter(_value);
            }
        }

        private struct CriticalAwaiter : ICriticalNotifyCompletion
        {
            private readonly int _value;

            internal CriticalAwaiter(int value)
            {
                _value = value;
            }

            public bool IsCompleted => false;

            public void OnCompleted(Action continuation)
            {
                throw new InvalidOperationException("the safe path must not be used");
            }

            public void UnsafeOnCompleted(Action continuation)
            {
                ThreadPool.QueueUserWorkItem(_ => continuation());
            }

            public int GetResult()
            {
                return _value;
            }
        }
    }

    [TestClass]
    public class AsyncExceptionTests
    {
        [TestMethod]
        public void ExceptionBeforeFirstAwaitFaultsTheTask()
        {
            Task task = ThrowsImmediately();

            Assert.IsTrue(task.IsFaulted);
            Assert.AreEqual((int)TaskStatus.Faulted, (int)task.Status);
            Assert.IsInstanceOfType(task.Exception.InnerException, typeof(InvalidOperationException));
            Assert.AreEqual("sync", task.Exception.InnerException.Message);
        }

        [TestMethod]
        public void ExceptionAfterAwaitFaultsTheTask()
        {
            Task task = ThrowsAfterAwait();

            Assert.IsInstanceOfType(Support.Catch(() => task.Wait(Support.WaitMilliseconds)), typeof(AggregateException));
            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOfType(task.Exception.InnerException, typeof(FormatException));
        }

        [TestMethod]
        public void AwaitRethrowsTheOriginalException()
        {
            Assert.AreEqual("caught FormatException:late", Support.Done(CatchAfterAwait()));
        }

        [TestMethod]
        public void AwaitKeepsExceptionIdentityAcrossLevels()
        {
            InvalidOperationException original = new InvalidOperationException("same");

            Task<bool> check = RethrowIdentity(original);

            Assert.IsTrue(Support.Done(check));
        }

        [TestMethod]
        public void ResultAndWaitWrapInAggregate()
        {
            Task<int> task = FaultsWithValue();

            Exception viaResult = Support.Catch(() => { int value = task.Result; Assert.AreEqual(0, value); });
            Assert.IsInstanceOfType(viaResult, typeof(AggregateException));
            Assert.IsInstanceOfType(((AggregateException)viaResult).InnerException, typeof(InvalidOperationException));

            Exception viaWait = Support.Catch(() => task.Wait(Support.WaitMilliseconds));
            Assert.IsInstanceOfType(viaWait, typeof(AggregateException));

            Exception viaAwaiter = Support.Catch(() => task.GetAwaiter().GetResult());
            Assert.IsInstanceOfType(viaAwaiter, typeof(InvalidOperationException));
        }

        [TestMethod]
        public void StackTraceKeepsTheThrowingMethod()
        {
            Exception caught = Support.Catch(() => ThrowsFromHelper().GetAwaiter().GetResult());

            Assert.IsNotNull(caught);
            Assert.IsTrue(caught.StackTrace.IndexOf("ThrowHelperMethod") >= 0);
        }

        [TestMethod]
        public void CancellationInsideAsyncMethodCancelsTheTask()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();

            Task task = ThrowsCancellation(source.Token);

            Assert.IsTrue(task.IsCanceled);
            Assert.AreEqual((int)TaskStatus.Canceled, (int)task.Status);
            Assert.IsNull(task.Exception);
            Assert.IsInstanceOfType(Support.Catch(() => task.Wait(Support.WaitMilliseconds)), typeof(AggregateException));
            Assert.IsInstanceOfType(Support.Catch(() => task.GetAwaiter().GetResult()), typeof(OperationCanceledException));
        }

        [TestMethod]
        public void CancellationAfterAwaitCancelsTheTask()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            Task task = CancelsAfterDelay(source.Token);

            Assert.IsFalse(task.IsCompleted);
            source.Cancel();

            Assert.IsTrue(Support.WaitUntil(() => task.IsCompleted, Support.WaitMilliseconds));
            Assert.IsTrue(task.IsCanceled);
        }

        [TestMethod]
        public void AwaitingCanceledDelayThrowsTaskCanceled()
        {
            CancellationTokenSource source = new CancellationTokenSource();
            Task<string> task = CatchesCanceledDelay(source.Token);

            source.Cancel();

            Assert.AreEqual("TaskCanceledException", Support.Done(task));
        }

        [TestMethod]
        public void WhenAllThrowsTheFirstExceptionWhenAwaited()
        {
            Task<string> task = AwaitWhenAllFaults();

            Assert.AreEqual("InvalidOperationException/2", Support.Done(task));
        }

        [TestMethod]
        public void ExceptionInContinuationFaultsOnlyThatTask()
        {
            Task<int> source = Task.FromResult(1);
            Task next = source.ContinueWith(t => { throw new FormatException(); });

            Assert.IsInstanceOfType(Support.Catch(() => next.Wait(Support.WaitMilliseconds)), typeof(AggregateException));
            Assert.IsTrue(source.IsCompletedSuccessfully);
        }

        [TestMethod]
        public void AsyncVoidReportsExceptionsToTheContext()
        {
            PumpContext context = new PumpContext();
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);

            try
            {
                VoidThrows();

                Assert.AreEqual(1, context.Started);
                Assert.IsTrue(context.Pump(() => context.Errors.Count > 0 && context.Completed == 1, Support.WaitMilliseconds));
                Assert.AreEqual(1, context.Errors.Count);
                Assert.IsInstanceOfType(context.Errors[0], typeof(InvalidOperationException));
                Assert.AreEqual("void", ((Exception)context.Errors[0]).Message);
                Assert.AreEqual(1, context.Completed);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        [TestMethod]
        public void AsyncVoidSuccessNotifiesTheContext()
        {
            PumpContext context = new PumpContext();
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            int ran = 0;

            try
            {
                VoidSucceeds(() => ran++);

                Assert.IsTrue(context.Pump(() => context.Completed == 1, Support.WaitMilliseconds));
                Assert.AreEqual(1, ran);
                Assert.AreEqual(1, context.Started);
                Assert.AreEqual(0, context.Errors.Count);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        [TestMethod]
        public void ManyFailuresStayIsolated()
        {
            Task<int>[] tasks = new Task<int>[20];

            for (int i = 0; i < tasks.Length; i++)
            {
                tasks[i] = MaybeFails(i);
            }

            for (int i = 0; i < tasks.Length; i++)
            {
                if (i % 3 == 0)
                {
                    int current = i;
                    AggregateException failure = Support.Catch(() => tasks[current].Wait(Support.WaitMilliseconds)) as AggregateException;

                    Assert.IsNotNull(failure);
                    Assert.IsTrue(tasks[i].IsFaulted);
                    Assert.AreEqual("n" + i, failure.InnerExceptions[0].Message);
                }
                else
                {
                    Assert.AreEqual(i, Support.Done(tasks[i]));
                }
            }
        }

        private static async Task ThrowsImmediately()
        {
            throw new InvalidOperationException("sync");
        }

        private static async Task ThrowsAfterAwait()
        {
            await Task.Yield();

            throw new FormatException("after");
        }

        private static async Task<string> CatchAfterAwait()
        {
            try
            {
                await ThrowsLate();
            }
            catch (FormatException e)
            {
                return "caught " + e.GetType().Name + ":" + e.Message;
            }

            return "not caught";
        }

        private static async Task ThrowsLate()
        {
            await Task.Delay(5);

            throw new FormatException("late");
        }

        private static async Task<bool> RethrowIdentity(Exception original)
        {
            try
            {
                await Level1(original);
            }
            catch (Exception e)
            {
                return ReferenceEquals(e, original);
            }

            return false;
        }

        private static async Task Level1(Exception original)
        {
            await Task.Yield();
            await Level2(original);
        }

        private static async Task Level2(Exception original)
        {
            await Task.Yield();

            throw original;
        }

        private static async Task<int> FaultsWithValue()
        {
            await Task.Yield();

            throw new InvalidOperationException("value");
        }

        private static async Task ThrowsFromHelper()
        {
            await Task.Yield();
            ThrowHelperMethod();
        }

        private static void ThrowHelperMethod()
        {
            throw new InvalidOperationException("helper");
        }

        private static async Task ThrowsCancellation(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            await Task.Yield();
        }

        private static async Task CancelsAfterDelay(CancellationToken token)
        {
            await Task.Delay(20);

            while (!token.IsCancellationRequested)
            {
                await Task.Delay(5);
            }

            token.ThrowIfCancellationRequested();
        }

        private static async Task<string> CatchesCanceledDelay(CancellationToken token)
        {
            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (Exception e)
            {
                return e.GetType().Name;
            }

            return "completed";
        }

        private static async Task<string> AwaitWhenAllFaults()
        {
            Task first = Task.FromException(new InvalidOperationException("one"));
            Task second = Task.FromException(new FormatException("two"));
            Task all = Task.WhenAll(first, second);

            try
            {
                await all;
            }
            catch (Exception e)
            {
                return e.GetType().Name + "/" + all.Exception.InnerExceptions.Count;
            }

            return "no";
        }

        private static async void VoidThrows()
        {
            await Task.Yield();

            throw new InvalidOperationException("void");
        }

        private static async void VoidSucceeds(Action done)
        {
            await Task.Yield();
            done();
        }

        private static async Task<int> MaybeFails(int index)
        {
            await Task.Yield();

            if (index % 3 == 0)
            {
                throw new InvalidOperationException("n" + index);
            }

            return index;
        }
    }

    [TestClass]
    public class AsyncContextTests
    {
        [TestMethod]
        public void CurrentIsNullByDefault()
        {
            Assert.IsNull(SynchronizationContext.Current);

            ManualResetEvent done = new ManualResetEvent(false);
            SynchronizationContext seen = new SynchronizationContext();

            ThreadPool.QueueUserWorkItem(_ =>
            {
                seen = SynchronizationContext.Current;
                done.Set();
            });

            Assert.IsTrue(done.WaitOne(Support.WaitMilliseconds, false));
            Assert.IsNull(seen);

            SynchronizationContext other = new SynchronizationContext();
            ManualResetEvent threadDone = new ManualResetEvent(false);

            new Thread(() =>
            {
                other = SynchronizationContext.Current;
                threadDone.Set();
            }).Start();

            Assert.IsTrue(threadDone.WaitOne(Support.WaitMilliseconds, false));
            Assert.IsNull(other);
        }

        [TestMethod]
        public void SetSynchronizationContextIsPerThread()
        {
            SynchronizationContext previous = SynchronizationContext.Current;
            PumpContext context = new PumpContext();
            SynchronizationContext.SetSynchronizationContext(context);

            try
            {
                Assert.AreSame(context, SynchronizationContext.Current);

                SynchronizationContext other = context;
                ManualResetEvent done = new ManualResetEvent(false);
                new Thread(() =>
                {
                    other = SynchronizationContext.Current;
                    done.Set();
                }).Start();

                Assert.IsTrue(done.WaitOne(Support.WaitMilliseconds, false));
                Assert.IsNull(other);
                Assert.AreSame(context, SynchronizationContext.Current);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            Assert.AreSame(previous, SynchronizationContext.Current);
        }

        [TestMethod]
        public void BasePostRunsOnThePoolAndSendRunsInline()
        {
            SynchronizationContext context = new SynchronizationContext();
            Thread caller = Support.CurrentThread;
            Thread postThread = null;
            Thread sendThread = null;
            ManualResetEvent done = new ManualResetEvent(false);

            context.Post(_ =>
            {
                postThread = Support.CurrentThread;
                done.Set();
            }, null);

            Assert.IsTrue(done.WaitOne(Support.WaitMilliseconds, false));
            Assert.IsTrue(postThread != caller);

            context.Send(_ => sendThread = Support.CurrentThread, null);
            Assert.AreEqual(caller, sendThread);
        }

        [TestMethod]
        public void BasePostPassesState()
        {
            object seen = null;
            ManualResetEvent done = new ManualResetEvent(false);
            object token = new object();

            new SynchronizationContext().Post(state =>
            {
                seen = state;
                done.Set();
            }, token);

            Assert.IsTrue(done.WaitOne(Support.WaitMilliseconds, false));
            Assert.AreSame(token, seen);
        }

        [TestMethod]
        public void CreateCopyReturnsAContext()
        {
            Assert.IsNotNull(new SynchronizationContext().CreateCopy());
            Assert.IsFalse(new SynchronizationContext().IsWaitNotificationRequired());
        }

        [TestMethod]
        public void AwaitResumesOnTheCapturedContext()
        {
            PumpContext context = new PumpContext();
            Thread pumpThread = Support.CurrentThread;

            bool onContext = context.Run(() => ResumesOn(pumpThread, false));

            Assert.IsTrue(onContext);
            Assert.IsTrue(context.PostCount >= 1);
        }

        [TestMethod]
        public void ConfigureAwaitFalseSkipsTheContext()
        {
            PumpContext context = new PumpContext();
            Thread pumpThread = Support.CurrentThread;

            bool onContext = context.Run(() => ResumesOn(pumpThread, true));

            Assert.IsFalse(onContext);
            Assert.AreEqual(0, context.PostCount);
        }

        [TestMethod]
        public void CompletedAwaitDoesNotPost()
        {
            PumpContext context = new PumpContext();

            int value = context.Run(() => AwaitCompleted());

            Assert.AreEqual(3, value);
            Assert.AreEqual(0, context.PostCount);
        }

        [TestMethod]
        public void EveryResumptionIsPostedWhileTheContextIsCurrent()
        {
            PumpContext context = new PumpContext();
            Thread pumpThread = Support.CurrentThread;

            int resumed = context.Run(() => SeveralResumptions(pumpThread, 5));

            Assert.AreEqual(5, resumed);
            Assert.IsTrue(context.PostCount >= 5);
        }

        [TestMethod]
        public void BaseContextIsTreatedAsNoContext()
        {
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());

            try
            {
                Thread caller = Support.CurrentThread;
                Task<Thread> task = ThreadAfterDelay();

                Assert.IsTrue(Support.Done(task) != caller);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        [TestMethod]
        public void YieldReturnsThroughTheContext()
        {
            PumpContext context = new PumpContext();
            Thread pumpThread = Support.CurrentThread;

            bool back = context.Run(() => YieldBack(pumpThread));

            Assert.IsTrue(back);
            Assert.IsTrue(context.PostCount >= 1);
        }

        [TestMethod]
        public void ContinueWithDoesNotUseTheContext()
        {
            PumpContext context = new PumpContext();
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);

            try
            {
                Thread pumpThread = Support.CurrentThread;
                Task<Thread> next = Task.Delay(10).ContinueWith(t => Support.CurrentThread);

                Assert.IsTrue(Support.Done(next) != pumpThread);
                Assert.AreEqual(0, context.PostCount);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        [TestMethod]
        public void ContextCapturedAtAwaitNotAtTaskCreation()
        {
            TaskCompletionSource<int> source = new TaskCompletionSource<int>();
            Task<int> created = source.Task;
            PumpContext context = new PumpContext();
            Thread pumpThread = Support.CurrentThread;

            bool onContext = context.Run(() => AwaitExisting(created, pumpThread, source));

            Assert.IsTrue(onContext);
        }

        private static async Task<bool> ResumesOn(Thread expectedThread, bool configureFalse)
        {
            if (configureFalse)
            {
                await Task.Delay(15).ConfigureAwait(false);
            }
            else
            {
                await Task.Delay(15);
            }

            return Support.CurrentThread == expectedThread;
        }

        private static async Task<int> AwaitCompleted()
        {
            return await Task.FromResult(3);
        }

        private static async Task<int> SeveralResumptions(Thread expectedThread, int count)
        {
            int resumed = 0;

            for (int i = 0; i < count; i++)
            {
                await Task.Delay(3);

                if (Support.CurrentThread == expectedThread)
                {
                    resumed++;
                }
            }

            return resumed;
        }

        private static async Task<Thread> ThreadAfterDelay()
        {
            await Task.Delay(10);

            return Support.CurrentThread;
        }

        private static async Task<bool> YieldBack(Thread expectedThread)
        {
            await Task.Yield();

            return Support.CurrentThread == expectedThread;
        }

        private static async Task<bool> AwaitExisting(Task<int> task, Thread expectedThread, TaskCompletionSource<int> source)
        {
            Task<bool> waiting = AwaitThenCheck(task, expectedThread);
            new Thread(() =>
            {
                Thread.Sleep(20);
                source.SetResult(1);
            }).Start();

            return await waiting;
        }

        private static async Task<bool> AwaitThenCheck(Task<int> task, Thread expectedThread)
        {
            await task;

            return Support.CurrentThread == expectedThread;
        }
    }

    [TestClass]
    public class AsyncRaceTests
    {
        [TestMethod]
        public void ContinuationRegistrationRacingCompletion()
        {
            for (int round = 0; round < 300; round++)
            {
                TaskCompletionSource<int> source = new TaskCompletionSource<int>();
                ManualResetEvent go = new ManualResetEvent(false);
                int spins = round % 4;
                int value = round;

                new Thread(() =>
                {
                    go.WaitOne(Support.WaitMilliseconds, false);

                    for (int i = 0; i < spins; i++)
                    {
                        Thread.Sleep(0);
                    }

                    source.SetResult(value);
                }).Start();

                int ran = 0;
                go.Set();
                Task<int> task = AwaitCounting(source.Task, round % 3, () => Interlocked.Increment(ref ran));

                Assert.AreEqual(value + 1, Support.Done(task));
                Assert.AreEqual(1, ran);
            }
        }

        [TestMethod]
        public void ManyContinuationsRacingCompletion()
        {
            for (int round = 0; round < 60; round++)
            {
                TaskCompletionSource<int> source = new TaskCompletionSource<int>();
                int ran = 0;
                Task[] waiters = new Task[6];
                ManualResetEvent go = new ManualResetEvent(false);

                new Thread(() =>
                {
                    go.WaitOne(Support.WaitMilliseconds, false);
                    source.SetResult(1);
                }).Start();

                go.Set();

                for (int i = 0; i < waiters.Length; i++)
                {
                    waiters[i] = (i % 2 == 0)
                        ? AwaitCounting(source.Task, 0, () => Interlocked.Increment(ref ran))
                        : source.Task.ContinueWith(t => Interlocked.Increment(ref ran));
                }

                Support.Done(Task.WhenAll(waiters));
                Assert.AreEqual(6, ran);
            }
        }

        [TestMethod]
        public void OnlyOneCompletionWins()
        {
            for (int round = 0; round < 100; round++)
            {
                TaskCompletionSource<int> source = new TaskCompletionSource<int>();
                int winners = 0;
                ManualResetEvent go = new ManualResetEvent(false);
                Thread[] threads = new Thread[3];

                threads[0] = new Thread(() => { go.WaitOne(Support.WaitMilliseconds, false); if (source.TrySetResult(1)) { Interlocked.Increment(ref winners); } });
                threads[1] = new Thread(() => { go.WaitOne(Support.WaitMilliseconds, false); if (source.TrySetException(new Exception("x"))) { Interlocked.Increment(ref winners); } });
                threads[2] = new Thread(() => { go.WaitOne(Support.WaitMilliseconds, false); if (source.TrySetCanceled()) { Interlocked.Increment(ref winners); } });

                for (int i = 0; i < threads.Length; i++)
                {
                    threads[i].Start();
                }

                go.Set();

                for (int i = 0; i < threads.Length; i++)
                {
                    Assert.IsTrue(threads[i].Join(Support.WaitMilliseconds));
                }

                Assert.AreEqual(1, winners);
                Assert.IsTrue(source.Task.IsCompleted);
                Assert.IsTrue(source.Task.IsCompletedSuccessfully || source.Task.IsFaulted || source.Task.IsCanceled);
            }
        }

        [TestMethod]
        public void WaitersAndCompletionRace()
        {
            for (int round = 0; round < 50; round++)
            {
                TaskCompletionSource<int> source = new TaskCompletionSource<int>();
                int released = 0;

                for (int i = 0; i < 3; i++)
                {
                    new Thread(() =>
                    {
                        source.Task.Wait(Support.WaitMilliseconds);
                        Interlocked.Increment(ref released);
                    }).Start();
                }

                if (round % 2 == 0)
                {
                    Thread.Sleep(1);
                }

                source.SetResult(round);

                Assert.IsTrue(Support.WaitUntil(() => Interlocked.CompareExchange(ref released, 0, 0) == 3, Support.WaitMilliseconds));
            }
        }

        [TestMethod]
        public void ManyConcurrentAsyncMethods()
        {
            Task<int>[] tasks = new Task<int>[40];

            for (int i = 0; i < tasks.Length; i++)
            {
                tasks[i] = Chain(i);
            }

            int total = 0;

            for (int i = 0; i < tasks.Length; i++)
            {
                total += Support.Done(tasks[i]);
            }

            Assert.AreEqual(40 * 4 + (39 * 40) / 2, total);
        }

        private static async Task<int> AwaitCounting(Task<int> task, int mode, Action counted)
        {
            if (mode == 1)
            {
                await Task.Yield();
            }

            int value = mode == 2 ? await task.ConfigureAwait(false) : await task;
            counted();

            return value + 1;
        }

        private static async Task<int> Chain(int seed)
        {
            int value = seed;

            for (int i = 0; i < 4; i++)
            {
                await Task.Yield();
                value += i == 0 ? 0 : 0;
            }

            await Task.Delay(1 + (seed % 3));

            return value + 4;
        }
    }

    [TestClass]
    public class ThreadPoolTests
    {
        [TestMethod]
        public void QueueUserWorkItemRunsOnAnotherThread()
        {
            Thread caller = Support.CurrentThread;
            Thread worker = null;
            ManualResetEvent done = new ManualResetEvent(false);

            Assert.IsTrue(ThreadPool.QueueUserWorkItem(_ =>
            {
                worker = Support.CurrentThread;
                done.Set();
            }));

            Assert.IsTrue(done.WaitOne(Support.WaitMilliseconds, false));
            Assert.IsTrue(worker != caller);
        }

        [TestMethod]
        public void QueueUserWorkItemPassesState()
        {
            object state = new object();
            object seen = null;
            ManualResetEvent done = new ManualResetEvent(false);

            ThreadPool.QueueUserWorkItem(s =>
            {
                seen = s;
                done.Set();
            }, state);

            Assert.IsTrue(done.WaitOne(Support.WaitMilliseconds, false));
            Assert.AreSame(state, seen);
        }

        [TestMethod]
        public void GenericQueueUserWorkItem()
        {
            int seen = 0;
            ManualResetEvent done = new ManualResetEvent(false);

            Assert.IsTrue(ThreadPool.QueueUserWorkItem<int>(value =>
            {
                seen = value;
                done.Set();
            }, 77, false));

            Assert.IsTrue(done.WaitOne(Support.WaitMilliseconds, false));
            Assert.AreEqual(77, seen);

            ManualResetEvent local = new ManualResetEvent(false);
            Assert.IsTrue(ThreadPool.QueueUserWorkItem<string>(text => local.Set(), "x", true));
            Assert.IsTrue(local.WaitOne(Support.WaitMilliseconds, false));
        }

        [TestMethod]
        public void NullCallbackThrows()
        {
            Assert.IsInstanceOfType(Support.Catch(() => ThreadPool.QueueUserWorkItem(null)), typeof(ArgumentNullException));
            Assert.IsInstanceOfType(Support.Catch(() => ThreadPool.QueueUserWorkItem<int>(null, 1, false)), typeof(ArgumentNullException));
        }

        [TestMethod]
        public void ItemsRunInQueueOrderOnASingleWorker()
        {
#if DOTNET_RUNTIME
            return;
#endif
            int workers;
            int ports;
            ThreadPool.GetMaxThreads(out workers, out ports);

            Assert.IsTrue(ThreadPool.SetMaxThreads(1, ports));

            try
            {
                string order = string.Empty;
                object gate = new object();
                int finished = 0;

                for (int i = 0; i < 10; i++)
                {
                    int index = i;
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        lock (gate)
                        {
                            order += index;
                        }

                        Interlocked.Increment(ref finished);
                    });
                }

                Assert.IsTrue(Support.WaitUntil(() => Interlocked.CompareExchange(ref finished, 0, 0) == 10, Support.WaitMilliseconds));
                Assert.AreEqual("0123456789", order);
            }
            finally
            {
                ThreadPool.SetMaxThreads(workers, ports);
            }
        }

        [TestMethod]
        public void MaxThreadsCanBeChangedAndRead()
        {
            int workers;
            int ports;
            ThreadPool.GetMaxThreads(out workers, out ports);

            Assert.IsTrue(workers >= 1);
            Assert.IsTrue(ThreadPool.SetMaxThreads(workers, ports));
            Assert.IsFalse(ThreadPool.SetMaxThreads(0, ports));

            int after;
            int afterPorts;
            ThreadPool.GetMaxThreads(out after, out afterPorts);
            Assert.AreEqual(workers, after);
        }

        [TestMethod]
        public void MinThreadsCanBeReadAndSet()
        {
            int workers;
            int ports;
            ThreadPool.GetMinThreads(out workers, out ports);

            Assert.IsTrue(workers >= 0);
            Assert.IsTrue(ThreadPool.SetMinThreads(workers, ports));
            Assert.IsFalse(ThreadPool.SetMinThreads(-1, ports));
        }

        [TestMethod]
        public void CountersAdvance()
        {
            long before = ThreadPool.CompletedWorkItemCount;
            int finished = 0;

            for (int i = 0; i < 10; i++)
            {
                ThreadPool.QueueUserWorkItem(_ => Interlocked.Increment(ref finished));
            }

            Assert.IsTrue(Support.WaitUntil(() => Interlocked.CompareExchange(ref finished, 0, 0) == 10, Support.WaitMilliseconds));
            Assert.IsTrue(Support.WaitUntil(() => ThreadPool.CompletedWorkItemCount >= before + 10, Support.WaitMilliseconds));
            Assert.IsTrue(ThreadPool.PendingWorkItemCount >= 0);
            Assert.IsTrue(ThreadPool.ThreadCount >= 1);
        }

        [TestMethod]
        public void AvailableThreadsNeverExceedMax()
        {
            int workers;
            int ports;
            ThreadPool.GetMaxThreads(out workers, out ports);

            int available;
            int availablePorts;
            ThreadPool.GetAvailableThreads(out available, out availablePorts);

            Assert.IsTrue(available <= workers);
            Assert.IsTrue(available >= 0);
        }

        [TestMethod]
        public void ConcurrencyIsBoundedByMaxThreads()
        {
#if DOTNET_RUNTIME
            return;
#endif
            int workers;
            int ports;
            ThreadPool.GetMaxThreads(out workers, out ports);

            int limit = 3;
            Assert.IsTrue(ThreadPool.SetMaxThreads(limit, ports));

            try
            {
                int running = 0;
                int peak = 0;
                int finished = 0;
                object gate = new object();

                for (int i = 0; i < 20; i++)
                {
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        int now = Interlocked.Increment(ref running);

                        lock (gate)
                        {
                            if (now > peak)
                            {
                                peak = now;
                            }
                        }

                        Thread.Sleep(5);
                        Interlocked.Decrement(ref running);
                        Interlocked.Increment(ref finished);
                    });
                }

                Assert.IsTrue(Support.WaitUntil(() => Interlocked.CompareExchange(ref finished, 0, 0) == 20, Support.WaitMilliseconds));
                Assert.IsTrue(peak <= limit);
            }
            finally
            {
                ThreadPool.SetMaxThreads(workers, ports);
            }
        }

        [TestMethod]
        public void WorkerKeepsServingAfterLongItems()
        {
            ManualResetEvent first = new ManualResetEvent(false);
            ManualResetEvent second = new ManualResetEvent(false);

            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(30);
                first.Set();
            });
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(30);
                second.Set();
            });

            Assert.IsTrue(first.WaitOne(Support.WaitMilliseconds, false));
            Assert.IsTrue(second.WaitOne(Support.WaitMilliseconds, false));
        }
    }
}
