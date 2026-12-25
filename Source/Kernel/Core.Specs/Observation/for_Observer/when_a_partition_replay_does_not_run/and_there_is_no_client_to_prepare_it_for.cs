// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_replay_does_not_run;

public class and_there_is_no_client_to_prepare_it_for : given.an_observer_with_counts_for_a_partition_whose_replay_does_not_run
{
    void Establish() => ReplayJobStartFails(StartJobError.CouldNotPrepareJobSteps, request => HasOutstandingJobs(new JobState
    {
        Id = JobId.New(),
        Status = JobStatus.Failed,
        Request = request,
        StatusChanges = [new() { Status = JobStatus.PreparingSteps }, new() { Status = JobStatus.Failed }]
    }));

    Task Because() => _observer.ReplayPartition(_partition);

    [Fact] void should_keep_the_total() => Total.ShouldEqual((EventCount)15UL);
    [Fact] void should_keep_the_partition_count_of_the_replayed_type() => _stored[_replayed.Id].ShouldEqual((EventCount)2UL);
    [Fact] void should_keep_the_partition_count_of_the_other_type() => _stored[_other].ShouldEqual((EventCount)3UL);
    [Fact] void should_release_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
