// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_the_current_retry_got_further : given.an_observer_with_subscription
{
    const string Partition = "partition";

    async Task Establish()
    {
        await _observer.PartitionFailed(Partition, 1UL, ["first"], string.Empty);
        await _observer.PartitionFailed(Partition, 3UL, ["later"], string.Empty);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    async Task Because()
    {
        var retry = _jobsManager.ReceivedCalls().SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>().Single();
        await _observer.PartitionFailed(Partition, 2UL, ["retry"], string.Empty, FailureKind.Handling, null, null, new PartitionFailureContext
        {
            RecoveryToken = retry.RecoveryToken
        });
        _jobsManager.ClearReceivedCalls();
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    [Fact] void should_resume_where_the_retry_failed() => _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(
        Arg.Is<RetryFailedPartitionRequest>(request => request.FromSequenceNumber == (EventSequenceNumber)2UL));
}
