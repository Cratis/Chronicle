// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// The discard of event 3 is reported while the earlier start for event 5 is being stored.
/// </summary>
public class and_an_earlier_discard_is_reported_while_the_earlier_retry_is_stored : given.an_observer_with_skip_detection
{
    readonly IStorage<FailedPartitions> _gatedStorage = Substitute.For<IStorage<FailedPartitions>, IStorageStats>();
    readonly TaskCompletionSource _write = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _gated;

    public and_an_earlier_discard_is_reported_while_the_earlier_retry_is_stored()
    {
        ((IStorageStats)_gatedStorage).Stats.Returns(new TestStorageStats());
        _gatedStorage.WriteStateAsync().Returns(_ => _gated ? _write.Task : Task.CompletedTask);
        _silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _gatedStorage : null!;
    }

    async Task Establish()
    {
        await _observer.PartitionFailed("Q", 7UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        _gated = true;
    }

    async Task Because()
    {
        var first = _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 5UL, 5UL)]);
        var second = _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 3UL, 3UL)]);
        _gated = false;
        _write.SetResult();
        await Task.WhenAll(first, second);
    }

    [Fact] void should_retry_from_the_earliest_discarded_event() => _gatedStorage.State.Partitions.Single().EffectiveRetryStart.ShouldEqual((EventSequenceNumber)3UL);
}
