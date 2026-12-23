// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_recovering_a_failed_partition_that_failed_again_later_without_a_retry : given.an_observer_with_subscription
{
    const string Partition = "SomePartition";

    async Task Establish()
    {
        await _observer.PartitionFailed(Partition, 1UL, ["first"], string.Empty);
        await _observer.PartitionFailed(Partition, 3UL, ["second"], string.Empty);
    }

    async Task Because() => await _observer.TryStartRecoverJobForFailedPartition((Key)Partition);

    [Fact] void should_start_one_recover_job() => _jobsManager.Received(1)
        .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());

    [Fact] void should_retry_from_the_first_failed_event() => _jobsManager.Received(1)
        .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(
            Arg.Is<RetryFailedPartitionRequest>(_ => _.FromSequenceNumber == (EventSequenceNumber)1UL));
}
