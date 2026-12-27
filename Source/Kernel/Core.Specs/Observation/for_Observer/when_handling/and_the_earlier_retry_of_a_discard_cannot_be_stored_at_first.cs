// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The write that moves the retry back to the discarded event fails once.
/// </summary>
public class and_the_earlier_retry_of_a_discard_cannot_be_stored_at_first : given.an_observer_with_skip_detection
{
    readonly IStorage<FailedPartitions> _rejectingStorage = Substitute.For<IStorage<FailedPartitions>, IStorageStats>();
    EventSequenceNumber _startAfterRejectedWrite;
    bool _reject;

    public and_the_earlier_retry_of_a_discard_cannot_be_stored_at_first()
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
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
        _startAfterRejectedWrite = RetryStart();
        _reject = false;
    }

    async Task Because() => await _observer.LiveDeliveriesDiscarded([]);

    [Fact] void should_keep_the_stored_start_when_the_write_fails() => _startAfterRejectedWrite.ShouldEqual((EventSequenceNumber)7UL);
    [Fact] void should_retry_from_the_discarded_event_once_it_is_stored() => RetryStart().ShouldEqual((EventSequenceNumber)5UL);

    EventSequenceNumber RetryStart() => _rejectingStorage.State.Partitions.Single().EffectiveRetryStart;
}
