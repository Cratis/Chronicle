// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_queued_partition_replay;

public class loses_its_activation_between_grant_and_start : a_partition_with_replay_requests
{
    int _startsAfterRestart;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor };
        await _definitionStorage.WriteStateAsync();
        await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
        await _observer.ReplayPartition(_partition);
        _loseStartAnswer = true;
        (await Catch.Exception(() => Complete(0))).ShouldBeOfExactType<TimeoutException>();
        _loseStartAnswer = false;
        await Crash();
    }

    async Task Because()
    {
        await ReturnToRouting();
        await _observer.Handle(_partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _heldBack)]);
        await _silo.TimerRegistry.FireAllAsync();
        await _observer.RunWatchdogAsync();
        _startsAfterRestart = _starts.Count - 2;
    }

    [Fact] void should_run_the_request_once_after_restart() => _startsAfterRestart.ShouldEqual(1);
    [Fact] void should_not_deliver_the_held_back_event_live() => _subscriber.DidNotReceive().OnNext(_partition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
}
