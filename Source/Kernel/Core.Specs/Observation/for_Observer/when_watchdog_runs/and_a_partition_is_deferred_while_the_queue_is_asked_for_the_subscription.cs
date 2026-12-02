// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

/// <summary>
/// A deferral interleaves with the watchdog. One that lands while the queue is being asked gives the partition a
/// retry that owns its recovery, so the answer the watchdog was waiting for no longer justifies re-routing.
/// </summary>
public class and_a_partition_is_deferred_while_the_queue_is_asked_for_the_subscription : given.an_observer_behind_on_a_relevant_event
{
    static readonly Key _deferredPartition = "deferred-partition";
    readonly FailedPartition _quarantinedPartition = new() { Partition = (Key)"quarantined-partition", IsQuarantined = true };

    void Establish()
    {
        _failedPartitionsStorage.State.Partitions = [_quarantinedPartition];
        _appendedEventsQueues.IsSubscribed(_observerKey).Returns(async _ =>
        {
            var now = DateTimeOffset.UtcNow;
            await _observer.PartitionDeferred(_deferredPartition, new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), _nextSequenceNumber));
            return false;
        });
    }

    async Task Because() => await _observer.RunWatchdogAsync();

    [Fact] void should_have_recorded_the_deferred_partition() => _failedPartitionsStorage.State.Partitions.Any(partition => partition.Partition == _deferredPartition && !partition.IsQuarantined).ShouldBeTrue();
    [Fact] void should_not_resubscribe_the_observer() => ShouldNotHaveResubscribed();
    [Fact] void should_not_start_catching_up() => ShouldNotHaveStartedCatchup();
    [Fact] void should_keep_the_partition_quarantined() => _quarantinedPartition.IsQuarantined.ShouldBeTrue();
}
