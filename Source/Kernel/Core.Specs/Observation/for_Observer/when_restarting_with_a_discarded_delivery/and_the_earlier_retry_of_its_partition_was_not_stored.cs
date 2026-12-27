// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_with_a_discarded_delivery;

/// <summary>
/// The retry of the failed partition starts at event 7. Moving it back to event 5 could not be stored before the activation ended.
/// </summary>
public class and_the_earlier_retry_of_its_partition_was_not_stored : given.an_observer_that_passed_the_discarded_delivery
{
    readonly IStorage<FailedPartitions> _rejectingStorage = Substitute.For<IStorage<FailedPartitions>, IStorageStats>();
    EventSequenceNumber _startBeforeRestart;
    bool _reject;

    public and_the_earlier_retry_of_its_partition_was_not_stored()
    {
        ((IStorageStats)_rejectingStorage).Stats.Returns(new TestStorageStats());
        _rejectingStorage.WriteStateAsync().Returns(_ => _reject ? Task.FromException(new TimeoutException("write timed out")) : Task.CompletedTask);
        _silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _rejectingStorage : null!;
    }

    async Task Establish()
    {
        await _observer.PartitionFailed("Q", 7UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        _reject = true;
        await Discard(5UL);
        _startBeforeRestart = RetryStart();
    }

    async Task Because()
    {
        await Restart();
        await _observer.LiveDeliveriesDiscarded([]);
    }

    [Fact] void should_not_have_moved_the_retry_before_the_restart() => _startBeforeRestart.ShouldEqual((EventSequenceNumber)7UL);
    [Fact] void should_retry_from_the_discarded_event() => RetryStart().ShouldEqual((EventSequenceNumber)5UL);

    EventSequenceNumber RetryStart() => _failedPartitionsStorage.State.Partitions.Single().EffectiveRetryStart;
}
