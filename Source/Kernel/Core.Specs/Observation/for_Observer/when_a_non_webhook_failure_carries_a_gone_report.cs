// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_non_webhook_failure_carries_a_gone_report : given.an_observer
{
    protected override Configuration.Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0 };

    async Task Because() => await _observer.PartitionFailed(
        "partition",
        42UL,
        ["410 Gone"],
        string.Empty,
        FailureKind.Handling,
        null,
        null,
        new PartitionFailureContext(WebhookDeliveryFailurePolicy.ParkPartition)
        {
            WebhookGone = new(_stateStorage.State.AlertLifecycleId, new("https://receiver.example", DateTimeOffset.UtcNow))
        });

    [Fact] void should_record_the_failed_delivery() => _failedPartitionsState.Partitions.Single().Attempts.Count().ShouldEqual(1);
    [Fact] void should_not_retire_the_observer() => _stateStorage.State.AlertDisposition.ShouldNotEqual(AlertDisposition.Retired);
    [Fact] void should_not_record_a_webhook_retirement() => _stateStorage.State.WebhookRetirement.ShouldBeNull();
}
