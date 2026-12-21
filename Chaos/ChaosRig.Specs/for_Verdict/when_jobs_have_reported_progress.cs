// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Jobs;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_Verdict;

/// <summary>
/// Specifies which jobs still block recovery and what their snapshots preserve.
/// </summary>
public class when_jobs_have_reported_progress : given.a_snapshot
{
    [Theory]
    [InlineData(JobStatus.Failed, 0)]
    [InlineData(JobStatus.CompletedWithFailures, 0)]
    [InlineData(JobStatus.CompletedSuccessfully, 0)]
    [InlineData(JobStatus.Running, 1)]
    [InlineData(JobStatus.Stopped, 1)]
    void should_block_on_nonterminal_jobs_only(JobStatus status, int exitCode)
    {
        var snapshot = Input with { Jobs = [RunningJob with { Status = status }] };
        var saved = Assert.IsType<VerdictInput>(JsonSerializer.Deserialize<VerdictInput>(JsonSerializer.Serialize(snapshot)));
        var job = Assert.Single(saved.Jobs);

        Assert.Equal(status, job.Status);
        Assert.Equal(1, job.Progress.SuccessfulSteps);
        Assert.Equal(exitCode, Verdict.Compare(saved).ExitCode);
    }
}
