// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_replay_of_a_reducer_that_can_be_rebuilt : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId)];

    protected override void BeforeActivation() => GivenAnEarlierFailureAt(30UL);

    void Establish()
    {
        GivenRecordedState(_jobId, 47UL);
        _sink.SupportsIsolatedReplace.Returns(true);
    }

    Task Because() => RouteAndRepair();

    [Fact] void should_retry_from_the_first_event() => Failed.Single().EffectiveRetryStart.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_retry_as_part_of_the_replay() => Failed.Single().ReplayEpoch.ShouldEqual(new ReplayEpoch(_jobId.Value));
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
