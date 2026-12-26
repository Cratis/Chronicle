// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// A failed partition no longer has the claim the read started with, and the recovery of failed partitions owns it.
/// </summary>
public class and_the_partition_fails_while_its_read_model_is_read : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    readonly TaskCompletionSource<LastHandledPosition> _position = new();
    bool _wasReading;

    void Establish() => _sink.GetLastHandledPosition(Arg.Any<Key>()).Returns(_ => _position.Task);

    async Task Because()
    {
        await LoseTheCatchUpAndRoute();
        var settling = _silo.TimerRegistry.FireAllAsync();
        _wasReading = !settling.IsCompleted;
        await _observer.PartitionFailed(_waitingPartition, _waitingEvent, ["It failed"], string.Empty);
        _position.SetResult(LastHandledPosition.At(_waitingEvent));
        await settling;
    }

    [Fact] void should_have_failed_during_the_read() => _wasReading.ShouldBeTrue();
    [Fact] void should_not_replay_the_partition() => Replays.ShouldBeEmpty();
    [Fact] void should_not_catch_the_partition_up() => PartitionsCaughtUpFromTheWaitingEvent.ShouldBeEmpty();
}
