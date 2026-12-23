// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_projection_replay_that_got_past_an_earlier_failure : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();

    protected override ObserverType TypeOfObserver => ObserverType.Projection;

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId, true)];

    protected override void BeforeActivation() => GivenAnEarlierFailureAt(30UL);

    void Establish() => GivenRecordedState(_jobId, 47UL);

    Task Because() => RouteAndRepair();

    [Fact] void should_move_the_failure_past_what_was_replayed() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)48UL);
    [Fact] void should_retry_from_after_what_was_replayed() => Failed.Single().EffectiveRetryStart.ShouldEqual((EventSequenceNumber)48UL);
}
