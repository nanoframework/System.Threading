//
// Copyright (c) .NET Foundation and Contributors
// See LICENSE file in the project root for full license information.
//

namespace System.Threading.Tasks
{
    /// <summary>
    /// Represents the current stage in the lifecycle of a <see cref="Task"/>.
    /// </summary>
    public enum TaskStatus
    {
        /// <summary>The task has been initialized but has not yet been scheduled.</summary>
        Created = 0,

        /// <summary>The task is waiting to be activated and scheduled internally by the infrastructure.</summary>
        WaitingForActivation = 1,

        /// <summary>The task has been scheduled for execution but has not yet begun executing.</summary>
        WaitingToRun = 2,

        /// <summary>The task is running but has not yet completed.</summary>
        Running = 3,

        /// <summary>The task has finished executing and is implicitly waiting for attached child tasks to complete.</summary>
        WaitingForChildrenToComplete = 4,

        /// <summary>The task completed execution successfully.</summary>
        RanToCompletion = 5,

        /// <summary>The task acknowledged cancellation by throwing an OperationCanceledException, or was canceled before it started.</summary>
        Canceled = 6,

        /// <summary>The task completed due to an unhandled exception.</summary>
        Faulted = 7,
    }
}
