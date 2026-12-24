// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

[PerFactSpecificationLifecycle]
public class and_a_job_resumes_after_its_step_progress_was_saved_without_proof : given.an_observer_and_a_partition_replay_job
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_failure_until_another_full_replay_proves_coverage(bool wildcard)
    {
        var interrupted = await StartReplay(wildcard, stepAlreadyCounted: true);

        var resumed = await interrupted.Resume();

        resumed.TryGetResult(out var success).ShouldBeTrue();
        success.ShouldEqual(ResumeJobSuccess.JobIsCompleted);
        PartitionIsFailed.ShouldBeTrue();
        PartitionIsHeld.ShouldBeFalse();

        var next = await StartReplay(wildcard);
        await CompleteStep(next);
        PartitionIsFailed.ShouldBeFalse();
        PartitionIsHeld.ShouldBeFalse();
    }
}
