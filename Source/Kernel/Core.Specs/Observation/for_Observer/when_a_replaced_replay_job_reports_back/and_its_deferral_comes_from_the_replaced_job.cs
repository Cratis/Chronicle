// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replaced_replay_job_reports_back;

public class and_its_deferral_comes_from_the_replaced_job : given.a_paused_replay_replaced_for_a_definition_change
{
    PartitionDeferral _current;

    static PartitionDeferral DeferralFrom(EventSequenceNumber resumeFrom)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), resumeFrom);
    }

    async Task Establish()
    {
        _current = DeferralFrom(100UL);
        await _observer.PartitionDeferred("partition", _current, null, null, new PartitionFailureContext { ReplayJobId = _replacementJob });
    }

    async Task Because() => await _observer.PartitionDeferred("partition", DeferralFrom(3UL), null, null, new PartitionFailureContext { ReplayJobId = _earlierJob });

    [Fact] void should_keep_the_deferral_of_the_replacement() => _failedPartitionsStorage.State.Partitions.Single().Deferral!.Id.ShouldEqual(_current.Id);
}
