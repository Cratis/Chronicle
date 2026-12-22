// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_gone_report_from_an_earlier_alert_lifecycle_arrives : given.a_webhook_observer
{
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
            WebhookGone = new(Guid.NewGuid(), new("https://receiver.example", DateTimeOffset.UtcNow))
        });

    [Fact] void should_still_record_the_failed_delivery() => _failedPartitionsState.Partitions.Single().Attempts.Count().ShouldEqual(1);
    [Fact] void should_park_the_partition() => _failedPartitionsState.Partitions.Single().IsQuarantined.ShouldBeTrue();
    [Fact] void should_not_retire_the_current_registration() => _stateStorage.State.AlertDisposition.ShouldNotEqual(AlertDisposition.Retired);
}
