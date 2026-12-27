// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// A replay moved the start of the recovery back while a recovery from the later event was running.
/// </summary>
public class when_others_report_after_a_replay_deferred_from_an_earlier_event : given.an_observer_with_subscription
{
    PartitionDeferral _first;
    FailedPartitionId _episode;

    static PartitionDeferral DeferralFrom(EventSequenceNumber resumeFrom)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), resumeFrom);
    }

    async Task Establish()
    {
        _first = DeferralFrom(100UL);
        await _observer.PartitionDeferred("partition", _first);
        _episode = _failedPartitionsState.Partitions.Single().Id;
        await _observer.PartitionDeferred("partition", DeferralFrom(3UL), null, null, new PartitionFailureContext { ReplayJobId = JobId.New() });
    }

    async Task Because()
    {
        await _observer.PartitionDeferred("partition", DeferralFrom(150UL));
        await _observer.PartitionDeferred("partition", DeferralFrom(120UL), _episode, _first.Id);
        await _observer.FailedPartitionRecovered("partition", 200UL, 200UL, _episode, _first.Id);
    }

    [Fact] void should_keep_the_partition_waiting_for_recovery() => _failedPartitionsState.IsFailed("partition").ShouldBeTrue();
    [Fact] void should_still_resume_from_the_event_the_replay_got_to() => _failedPartitionsState.Partitions.Single().Deferral!.ResumeFrom.ShouldEqual(new EventSequenceNumber(3));
}
