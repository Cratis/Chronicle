// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_an_older_retry_fails_after_a_partition_replay_failed : given.a_partition_replay_of_a_failed_partition
{
    async Task Because()
    {
        await ReportReplayFailure();
        await _observer.PartitionReplayed(Partition, 2UL, EventSequenceNumber.Unavailable, [], null, _replay);
        await _observer.PartitionFailed(Partition, 5UL, ["retry"], string.Empty, FailureKind.Handling, null, null, new PartitionFailureContext(ReplayEpoch: _retry.ReplayEpoch, ReplayUpTo: _retry.ReplayUpTo)
        {
            RecoveryToken = _retry.RecoveryToken
        });
        _jobsManager.ClearReceivedCalls();
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    [Fact] void should_retry_from_the_replay_failure_with_its_epoch_and_bound() => _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(
        Arg.Is<RetryFailedPartitionRequest>(request => request.FromSequenceNumber == (EventSequenceNumber)3UL && request.ReplayEpoch == _epoch && request.ReplayUpTo == (EventSequenceNumber)7UL));
}
