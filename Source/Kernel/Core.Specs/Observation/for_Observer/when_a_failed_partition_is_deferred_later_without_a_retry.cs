// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_failed_partition_is_deferred_later_without_a_retry : given.an_observer_with_subscription
{
    FailedPartition _failure;

    async Task Establish() => await _observer.PartitionFailed("partition", 42UL, ["failure"], string.Empty);

    async Task Because()
    {
        var now = DateTimeOffset.UtcNow;
        await _observer.PartitionDeferred("partition", new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), new(45)));
        _failure = _failedPartitionsState.Partitions.Single();
    }

    [Fact] void should_keep_the_earlier_start() => _failure.EffectiveRetryStart.ShouldEqual(new EventSequenceNumber(42));
    [Fact] void should_not_defer_from_a_position_past_that_start() => _failure.Deferral!.ResumeFrom.ShouldEqual(new EventSequenceNumber(42));
}
