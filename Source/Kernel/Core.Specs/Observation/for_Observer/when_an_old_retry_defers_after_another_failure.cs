// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_an_old_retry_defers_after_another_failure : given.an_observer_with_subscription
{
    const string Partition = "partition";

    async Task Establish()
    {
        await _observer.PartitionFailed(Partition, 4UL, ["first failure"], string.Empty);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    async Task Because()
    {
        var retry = _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Single();
        await _observer.PartitionFailed(Partition, 3UL, ["intervening failure"], string.Empty);
        var now = DateTimeOffset.UtcNow;
        var deferral = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), 6UL);
        await _observer.PartitionDeferred(Partition, deferral, retry.EpisodeId, retry.DeferralId, new PartitionFailureContext { RecoveryToken = retry.RecoveryToken });
    }

    [Fact] void should_persist_the_first_event_not_known_to_be_handled() =>
        _failedPartitionsState.Partitions.Single().Deferral!.ResumeFrom.ShouldEqual(new EventSequenceNumber(3));
}
