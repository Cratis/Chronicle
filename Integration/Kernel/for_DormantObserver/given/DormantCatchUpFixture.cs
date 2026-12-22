// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Kernel.Integration.for_DormantObserver.given;

/// <summary>
/// Hosts a kernel whose dormant observers resume from their cursor only when at most one event is waiting, so every larger gap
/// is left to a catch-up.
/// </summary>
public class DormantCatchUpFixture : DormantObserverFixture
{
    /// <summary>
    /// Gets the durations of the calls that resumed a job.
    /// </summary>
    public JobResumeTimer Resumes { get; } = new();

    /// <summary>
    /// Gets the calls to observers and jobs that failed.
    /// </summary>
    public FailedGrainCalls Failures { get; } = new();
}
