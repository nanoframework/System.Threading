//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

using System.Runtime.ExceptionServices;

namespace System.Threading.Tasks
{
    internal static class AsyncHelpers
    {
        private static readonly WaitCallback s_throwOnPool = Throw;
        private static readonly SendOrPostCallback s_throwOnContext = Throw;

        internal static void ThrowAsync(Exception exception, SynchronizationContext context)
        {
            ExceptionDispatchInfo info = ExceptionDispatchInfo.Capture(exception);

            if (context != null)
            {
                try
                {
                    context.Post(s_throwOnContext, info);
                    return;
                }
                catch
                {
                }
            }

            ThreadPool.Enqueue(s_throwOnPool, info);
        }

        private static void Throw(object state)
        {
            ((ExceptionDispatchInfo)state).Throw();
        }
    }
}
