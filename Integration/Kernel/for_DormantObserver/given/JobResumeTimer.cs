// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Kernel.Integration.for_DormantObserver.given;

/// <summary>
/// Measures how long every call that resumes a job takes to be answered.
/// </summary>
public class JobResumeTimer : IIncomingGrainCallFilter
{
    readonly ConcurrentQueue<(string Target, TimeSpan Elapsed)> _answered = new();

    /// <inheritdoc/>
    public async Task Invoke(IIncomingGrainCallContext context)
    {
        if (context.MethodName != nameof(IJob.Resume))
        {
            await context.Invoke();
            return;
        }

        var elapsed = Stopwatch.StartNew();
        try
        {
            await context.Invoke();
        }
        finally
        {
            _answered.Enqueue((context.TargetId.ToString(), elapsed.Elapsed));
        }
    }

    /// <summary>
    /// Gets how long the answered resumes of a job took.
    /// </summary>
    /// <param name="jobId">The <see cref="JobId"/> of the job.</param>
    /// <returns>The durations, in the order the resumes were answered.</returns>
    public IReadOnlyList<TimeSpan> For(JobId jobId) =>
        [.. _answered.Where(_ => _.Target.Contains(jobId.Value.ToString("N"), StringComparison.OrdinalIgnoreCase)).Select(_ => _.Elapsed)];
}
