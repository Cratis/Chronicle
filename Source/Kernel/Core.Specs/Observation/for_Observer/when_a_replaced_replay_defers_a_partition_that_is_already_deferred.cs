// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// The observer-wide claim belongs to the replay that replaced the reporting one.
/// </summary>
public class when_a_replaced_replay_defers_a_partition_that_is_already_deferred : given.an_observer_with_subscription
{
    PartitionDeferral _current;

    static PartitionDeferral DeferralFrom(EventSequenceNumber resumeFrom)
    {
        var now = DateTimeOffset.UtcNow;
        return new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), resumeFrom);
    }

    async Task Establish()
    {
        var epoch = await _observer.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverReplay, EventSequenceNumber.First);
        _observer.AttachObserverWideJob(epoch!.Value, JobId.New());
        _current = DeferralFrom(100UL);
        await _observer.PartitionDeferred("partition", _current);
    }

    async Task Because() => await _observer.PartitionDeferred("partition", DeferralFrom(3UL), null, null, new PartitionFailureContext { ReplayJobId = JobId.New() });

    [Fact] void should_keep_the_deferral_it_has() => _failedPartitionsState.Partitions.Single().Deferral!.Id.ShouldEqual(_current.Id);
}
