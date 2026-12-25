// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_after_a_missed_event;

public class and_a_reactor_partition_is_replayed : given.a_reactor_that_missed_an_event
{
    ReplayObserverPartitionRequest _request;

    async Task Because()
    {
        _jobsManager.ClearReceivedCalls();
        await _observer.ReplayPartition(partition);
        _request = StartedRequests<ReplayObserverPartitionRequest>().Single();
        await RunPartitionStep(new(_request.ObserverKey, _request.ObserverType, _request.Key, _request.FromSequenceNumber, _request.ToSequenceNumber, EventObservationState.Replay, _request.EventTypes));
    }

    [Fact] void should_replay_a_reactor() => _request.ObserverType.ShouldEqual(ObserverType.Reactor);
    [Fact] void should_read_from_the_start() => _request.FromSequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_read_to_the_end() => _request.ToSequenceNumber.ShouldEqual(EventSequenceNumber.Max);
    [Fact] void should_not_have_delivered_the_event_before_the_replay() => _deliveredBeforeTheReplay.ShouldBeFalse();
    [Fact] void should_not_have_a_failed_partition_before_the_replay() => _failedBeforeTheReplay.ShouldBeFalse();
    [Fact] void should_have_recorded_the_missed_event_as_handled_before_the_replay() => _lastHandledBeforeTheReplay.ShouldEqual(new EventSequenceNumber(44));
    [Fact] void should_have_moved_past_the_missed_event_before_the_replay() => _nextBeforeTheReplay.ShouldEqual(new EventSequenceNumber(45));
    [Fact] void should_deliver_the_missed_event() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(44));
}
