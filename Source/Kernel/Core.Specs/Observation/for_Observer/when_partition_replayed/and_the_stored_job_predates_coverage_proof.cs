// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_the_stored_job_predates_coverage_proof : given.a_failure_without_a_position
{
    void Establish() => _job = new JobStateWithLastHandledEvent
    {
        Id = _job.Id,
        Type = _job.Type,
        Status = _job.Status,
        Created = _job.Created,
        Request = _job.Request,
        Progress = _job.Progress,
        HandledAllEvents = true
    };

    Task Because() => CompleteReplay();

    [Fact] void should_keep_the_failure() => PartitionIsFailed.ShouldBeTrue();
    [Fact] void should_release_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
