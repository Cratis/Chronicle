// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_is_cancelled;

public class and_the_observer_is_replaying : given.an_observer_with_subscription_for_specific_event_type
{
    int _writesAfterFirstCancellation;

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            IsReplaying = true,
            LastHandledEventSequenceNumber = 99UL,
            NextEventSequenceNumber = 100UL
        };
        _stateStorage.State.ReplayingPartitions.Add("replaying");
        _eventSequence.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.ReplayCancelled(null, JobId.New());
        _writesAfterFirstCancellation = _storageStats.Writes;
        await _observer.ReplayCancelled(null, JobId.New());
    }

    [Fact] void should_end_the_replay() => _stateStorage.State.IsReplaying.ShouldBeFalse();
    [Fact] void should_clear_partition_replay_markers() => _stateStorage.State.ReplayingPartitions.ShouldBeEmpty();
    [Fact] void should_keep_the_handled_position() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)99UL);
    [Fact] void should_keep_the_next_position() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)100UL);
    [Fact] async Task should_route_from_the_retained_position() => await _eventSequence.Received(1).GetNextSequenceNumberGreaterOrEqualTo(100UL, Arg.Any<IEnumerable<EventType>>());
    [Fact] async Task should_resume_observing() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Observing>();
    [Fact] void should_not_write_again_when_cancelled_twice() => _storageStats.Writes.ShouldEqual(_writesAfterFirstCancellation);
}
