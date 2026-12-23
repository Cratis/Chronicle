// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_replay_that_handled_all_events : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId)];

    void Establish() => GivenRecordedState(_jobId, 50UL, true);

    Task Because() => RouteAndRepair();

    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_fail_the_partition() => Failed.ShouldBeEmpty();
    [Fact] void should_tell_the_clients_that_the_replay_of_the_partition_ended() => _observerServiceClient.Received(1).EndReplayPartitionFor(Arg.Any<ObserverDetails>(), _partition);
}
