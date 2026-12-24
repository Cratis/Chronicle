// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_deferred_partition_defers_again_after_progress : given.an_observer_with_subscription
{
    const string Partition = "partition";

    async Task Establish()
    {
        var now = DateTimeOffset.UtcNow;
        await _observer.PartitionDeferred(Partition, new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now.AddMinutes(-2), now.AddMinutes(-1), 4UL));
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    async Task Because()
    {
        var retry = _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Single();
        var now = DateTimeOffset.UtcNow;
        var deferral = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), 6UL);
        await _observer.PartitionDeferred(Partition, deferral, retry.EpisodeId, retry.DeferralId, new PartitionFailureContext { RecoveryToken = retry.RecoveryToken });
    }

    [Fact] void should_persist_the_first_event_not_known_to_be_handled() =>
        _failedPartitionsState.Partitions.Single().Deferral!.ResumeFrom.ShouldEqual(new EventSequenceNumber(6));
}
