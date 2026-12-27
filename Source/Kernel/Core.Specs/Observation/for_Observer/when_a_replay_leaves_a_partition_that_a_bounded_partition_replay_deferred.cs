// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// The replay leaves every later event of the partition to the recovery, so the bound of the earlier partition replay must not end it.
/// </summary>
public class when_a_replay_leaves_a_partition_that_a_bounded_partition_replay_deferred : given.an_observer_with_subscription
{
    static PartitionDeferral DeferralFrom(EventSequenceNumber resumeFrom)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), resumeFrom);
    }

    async Task Establish() => await _observer.PartitionDeferred("partition", DeferralFrom(4UL), null, null, new ReplayEpoch(Guid.NewGuid()), 5UL);

    async Task Because() => await _observer.PartitionDeferred("partition", DeferralFrom(3UL), null, null, new PartitionFailureContext { ReplayJobId = JobId.New() });

    [Fact] void should_recover_without_a_bound() => _failedPartitionsState.Partitions.Single().ReplayUpTo.ShouldBeNull();
    [Fact] void should_not_continue_the_partition_replay() => _failedPartitionsState.Partitions.Single().ReplayEpoch.ShouldBeNull();
}
