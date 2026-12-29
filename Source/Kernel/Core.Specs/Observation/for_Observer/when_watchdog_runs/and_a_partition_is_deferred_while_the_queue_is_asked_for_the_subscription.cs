// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

/// <summary>
/// A deferral interleaves with the watchdog. Its retry owns that partition, not the lost queue subscription.
/// </summary>
public class and_a_partition_is_deferred_while_the_queue_is_asked_for_the_subscription : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    static readonly Key _deferredPartition = "deferred-partition";
    static readonly EventSequenceNumber _deferredEvent = 4UL;
    PartitionDeferral _deferral;
    PartitionDeferral? _deferralAfterRepair;
    EventSequenceNumber[] _deliveredDuringRepair;
    bool _startedRetryDuringRepair;

    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), _deferredEvent);
        _events.Append(_deferredEvent.Value, _deferredPartition.ToString());
        Failure.IsQuarantined = true;
        _appendedEventsQueues.IsSubscribed(_observerKey).Returns(async _ =>
        {
            if (!_queueHoldsSubscription) await _observer.PartitionDeferred(_deferredPartition, _deferral);
            return _queueHoldsSubscription;
        });
    }

    async Task Because()
    {
        await RecoverAndDeliver(() => _observer.RunWatchdogAsync());
        _startedRetryDuringRepair = StartedRequests<RetryFailedPartitionRequest>().Any();
        _deliveredDuringRepair = [.. _receivedByHealthyClient];
        var deferred = _failedPartitionsStorage.State.Partitions.Single(_ => _.Partition == _deferredPartition);
        _deferralAfterRepair = deferred.Deferral;
        // Move the saved deadline into the past rather than waiting for the circuit to reopen.
        deferred.Deferral = _deferral with { Until = DateTimeOffset.UtcNow.AddMinutes(-1) };
        await Retry(key: _deferredPartition);
    }

    [Fact] void should_keep_the_deferral() => _deferralAfterRepair.ShouldEqual(_deferral);
    [Fact] void should_resume_delivery_to_the_healthy_partition() => _deliveredDuringRepair.SequenceEqual([MissedHealthyEvent, next_healthy_event]).ShouldBeTrue();
    [Fact] void should_not_start_the_deferred_retry() => _startedRetryDuringRepair.ShouldBeFalse();
    [Fact] void should_deliver_the_deferred_event_once_the_retry_is_due() => TimesReceived(_deferredEvent).ShouldEqual(1);
    [Fact] void should_keep_the_partition_quarantined() => Failure.IsQuarantined.ShouldBeTrue();
}
