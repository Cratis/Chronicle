// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_replay_already_recorded_as_failed : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId)];

    protected override void BeforeActivation() => GivenAnEarlierFailureAt(20UL, new(_jobId.Value));

    Task Because() => RouteAndRepair();

    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_leave_the_failure_to_its_retry() => Failed.Single().Attempts.Count().ShouldEqual(1);
}
