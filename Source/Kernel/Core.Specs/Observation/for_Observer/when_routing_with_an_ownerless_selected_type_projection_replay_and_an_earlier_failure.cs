// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_selected_type_projection_replay_and_an_earlier_failure : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override ObserverType TypeOfObserver => ObserverType.Projection;

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId, false)];

    protected override void BeforeActivation() => GivenAnEarlierFailureAt(30UL);

    void Establish() => GivenRecordedState(_jobId, 47UL);

    Task Because() => RouteAndRepair();

    [Fact] void should_keep_the_position_of_the_failure() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)30UL);
}
