// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A retry from event 7 recovers the partition while the discard of event 3 waits to be stored. The retry never read event 3.
/// </summary>
public class and_a_retry_recovers_its_partition_while_an_earlier_discard_waits : given.an_observer_with_skip_detection
{
    readonly IStorage<FailedPartitions> _gatedStorage = Substitute.For<IStorage<FailedPartitions>, IStorageStats>();
    readonly TaskCompletionSource _write = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _gated;
    RetryFailedPartitionRequest _retry;

    public and_a_retry_recovers_its_partition_while_an_earlier_discard_waits()
    {
        ((IStorageStats)_gatedStorage).Stats.Returns(new TestStorageStats());
        _gatedStorage.WriteStateAsync().Returns(_ => _gated ? _write.Task : Task.CompletedTask);
        _silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _gatedStorage : null!;
    }

    async Task Establish()
    {
        await _observer.PartitionFailed("Q", 7UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 10UL, RunningState = ObserverRunningState.Active };
        await _observer.TryStartRecoverJobForFailedPartition("Q");
        _retry = _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).OfType<RetryFailedPartitionRequest>().Single();
        PersistStartedPartitionCatchUps();
        EventSequenceDoesNotHaveNextEvent(10UL);
        _gated = true;
    }

    async Task Because()
    {
        var other = _observer.PartitionFailed("R", 8UL, ["failed"], string.Empty);
        var recovery = _observer.FailedPartitionRecovered("Q", 9UL, 9UL, retryStart: _retry.FromSequenceNumber, recoveryToken: _retry.RecoveryToken);
        var discard = _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("Q", 3UL, 3UL)]);
        _gated = false;
        _write.SetResult();
        await Task.WhenAll(other, recovery, discard);
    }

    [Fact] void should_have_recovered_the_partition() => _gatedStorage.State.Partitions.Select(_ => _.Partition.ToString()).ShouldContainOnly("R");
    [Fact] void should_catch_up_from_the_discarded_event() =>
        _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(_ => _.FromSequenceNumber == 3UL));
}
