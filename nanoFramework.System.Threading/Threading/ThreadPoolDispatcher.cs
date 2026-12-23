//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

namespace System.Threading
{
    internal static class ThreadPoolDispatcher
    {
        internal static int MaxThreads => ThreadPoolNative.GetInfo(ThreadPoolNative.InfoMaxThreads);

        internal static int ThreadCount => ThreadPoolNative.GetInfo(ThreadPoolNative.InfoThreadCount);

        internal static int BusyThreadCount => ThreadPoolNative.GetInfo(ThreadPoolNative.InfoBusyThreads);

        internal static long PendingWorkItemCount => ThreadPoolNative.GetInfo(ThreadPoolNative.InfoPending);

        internal static long CompletedWorkItemCount => ThreadPoolNative.GetInfo(ThreadPoolNative.InfoCompleted);

        internal static bool TrySetMaxThreads(int maxThreads)
        {
            return ThreadPoolNative.SetMaxThreads(maxThreads);
        }

        internal static void Enqueue(WaitCallback callback, object state)
        {
            ThreadPoolNative.Enqueue(callback, state);
        }
    }
}
