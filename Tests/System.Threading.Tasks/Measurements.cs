//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

#if !DOTNET_RUNTIME
using System.Collections;
using nanoFramework.TestFramework;

namespace System.Threading.Tasks.Tests
{
    [TestClass]
    public class MemoryTests
    {
        private const int Count = 100;

        [TestMethod]
        public void PendingAwaitCost()
        {
            long baseline = Measure(0);
            long oneLevel = Measure(1);
            long threeLevels = Measure(3);

            Support.Write("heap bytes per source (task + completion source): " + baseline / Count);
            Support.Write("heap bytes per pending await, 1 level: " + (oneLevel - baseline) / Count);
            Support.Write("heap bytes per pending await chain, 3 levels: " + (threeLevels - baseline) / Count);

            Assert.IsTrue((oneLevel - baseline) / Count < 2048);
        }

        [TestMethod]
        public void PendingDelayCost()
        {
            GC.Collect();
            long before = GC.GetTotalMemory(false);

            Task[] delays = new Task[Count];

            for (int i = 0; i < delays.Length; i++)
            {
                delays[i] = Task.Delay(60000);
            }

            GC.Collect();
            long after = GC.GetTotalMemory(false);

            Support.Write("heap bytes per pending Delay: " + (after - before) / Count);
            Assert.IsTrue(delays.Length == Count);
        }

        [TestMethod]
        public void CompletedTasksAreReclaimed()
        {
            GC.Collect();
            long before = GC.GetTotalMemory(false);

            for (int i = 0; i < 200; i++)
            {
                TaskCompletionSource<int> source = new TaskCompletionSource<int>();
                Task t = Chain(source.Task, 2);
                source.SetResult(i);
                Support.Done(t);
            }

            GC.Collect();
            long after = GC.GetTotalMemory(false);

            Support.Write("heap difference after 200 completed chains: " + (after - before));
            Assert.IsTrue(after - before < 4096);
        }

        private static long Measure(int levels)
        {
            GC.Collect();
            long before = GC.GetTotalMemory(false);

            TaskCompletionSource<int>[] sources = new TaskCompletionSource<int>[Count];
            Task[] pending = new Task[Count];

            for (int i = 0; i < Count; i++)
            {
                sources[i] = new TaskCompletionSource<int>();

                if (levels > 0)
                {
                    pending[i] = Chain(sources[i].Task, levels);
                }
            }

            GC.Collect();
            long after = GC.GetTotalMemory(false);

            for (int i = 0; i < Count; i++)
            {
                sources[i].SetResult(i);

                if (levels > 0)
                {
                    Support.Done(pending[i]);
                }
            }

            return after - before;
        }

        private static async Task Chain(Task<int> source, int levels)
        {
            if (levels == 1)
            {
                await source;
            }
            else
            {
                await Chain(source, levels - 1);
            }
        }
    }
}
#endif
