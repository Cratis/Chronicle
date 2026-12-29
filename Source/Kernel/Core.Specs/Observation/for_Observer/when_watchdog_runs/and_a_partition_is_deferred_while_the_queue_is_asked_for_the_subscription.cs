// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

/// <summary>
/// A deferral interleaves with the watchdog. Its retry owns that partition, not the lost queue subscription.
/// </summary>
public class and_a_partition_is_deferred_while_the_queue_is_asked_for_the_subscription : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    static readonly Key _deferredPartition = "deferred-partition";
    PartitionDeferral _deferral;

    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), missed_healthy_event);
        Failure.IsQuarantined = true;
        _appendedEventsQueues.IsSubscribed(_observerKey).Returns(async _ =>
        {
            if (!_queueHoldsSubscription) await _observer.PartitionDeferred(_deferredPartition, _deferral);
            return _queueHoldsSubscription;
        });
    }

    Task Because() => RecoverAndDeliver(() => _observer.RunWatchdogAsync());

    [Fact] void should_keep_the_deferral() => _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == _deferredPartition).Deferral.ShouldEqual(_deferral);
    [Fact] void should_resume_delivery_to_the_healthy_partition() => ShouldHaveDeliveredOnlyHealthyEvents();
    [Fact] void should_not_start_the_deferred_retry() => ShouldNotHaveStartedARetry();
    [Fact] void should_keep_the_partition_quarantined() => Failure.IsQuarantined.ShouldBeTrue();
}
