// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_replay_does_not_run;

public class and_the_counts_cannot_be_stored : given.an_observer_with_counts_for_a_partition_whose_replay_does_not_run
{
    bool _releasedBeforeRetry;

    void Establish() => _observerHandledCountsStorage
        .Increment(_observerId, Arg.Any<IReadOnlyCollection<KeyValuePair<Key, IReadOnlyDictionary<EventTypeId, EventCount>>>>())
        .Returns(Task.FromException(new InvalidOperationException("storage unavailable")), Task.CompletedTask);

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        _releasedBeforeRetry = !_stateStorage.State.ReplayingPartitions.Contains(_partition);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_release_the_partition_anyway() => _releasedBeforeRetry.ShouldBeTrue();
    [Fact] void should_catch_up_from_the_held_back_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == _partition && _.FromSequenceNumber == _heldBack));
    [Fact] void should_restore_the_total_on_the_next_flush() => Total.ShouldEqual((EventCount)15UL);
}
