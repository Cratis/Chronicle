// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_replay_defers_a_partition_that_is_deferred_from_a_later_event : given.an_observer_with_subscription
{
    static PartitionDeferral DeferralFrom(EventSequenceNumber resumeFrom)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), resumeFrom);
    }

    async Task Establish() => await _observer.PartitionDeferred("partition", DeferralFrom(100UL));

    async Task Because() => await _observer.PartitionDeferred("partition", DeferralFrom(3UL), null, null, new PartitionFailureContext { ReplayJobId = JobId.New() });

    [Fact] void should_resume_from_the_event_the_replay_got_to() => _failedPartitionsState.Partitions.Single().Deferral!.ResumeFrom.ShouldEqual(new EventSequenceNumber(3));
}
