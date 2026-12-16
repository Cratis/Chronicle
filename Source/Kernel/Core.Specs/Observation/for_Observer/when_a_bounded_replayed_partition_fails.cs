// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_bounded_replayed_partition_fails : given.a_webhook_observer
{
    static readonly ReplayEpoch _epoch = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000008"));

    async Task Because() => await _observer.PartitionFailed("partition", 42UL, ["503"], string.Empty, FailureKind.Handling, null, null, new PartitionFailureContext(WebhookDeliveryFailurePolicy.Retry, null, _epoch, 50UL));

    [Fact] void should_record_the_replay_bound() => _failedPartitionsState.Partitions.Single().ReplayUpTo.ShouldEqual((EventSequenceNumber)50UL);
}
