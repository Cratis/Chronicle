// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_catch_up_reports_again;

/// <summary>
/// A stopped job keeps its id when it is resumed. It registers its partitions again, so its next report ends a new
/// round even when it reached the same position.
/// </summary>
public class and_the_job_was_resumed_in_between : given.a_newer_catch_up_started_after_a_stale_one
{
    static readonly Key _partition = "resumed-partition";
    bool _registered;

    void Establish() => _jobStorage.GetJob(Arg.Any<JobId>()).Returns(Catch<JobState, JobError>.FromError(JobError.NotFound));

    async Task Because()
    {
        await StartNewerCatchUp();
        await _observer.CaughtUp(_newerJob, 5UL, 7UL);

        // The next catch-up gets the same job, as the job store no longer lists it as concluded.
        await StartNewerCatchUp();
        _registered = await _observer.RegisterCatchingUpPartitions(_newerJob, _newerClaim?.Epoch.Value, [_partition], false, true);
        await _observer.CaughtUp(_newerJob, 5UL, 7UL);
    }

    [Fact] void should_have_registered_the_partition() => _registered.ShouldBeTrue();
    [Fact] void should_release_the_partition() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_partition);
}
