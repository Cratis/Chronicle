// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_two_partitions_recover_together : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_stop_at_the_event_neither_recovery_handled(bool laterPartitionFirst)
    {
        _events.Append(44, "waiting-partition");
        _events.Append(45, partition.Value.ToString()!);
        await _observer.PartitionFailed(other_partition, _undelivered, ["failed"], string.Empty, FailureKind.Handling);
        await _observer.TryStartRecoverJobForFailedPartition(partition);
        await _observer.TryStartRecoverJobForFailedPartition(other_partition);
        var requests = StartedRequests<RetryFailedPartitionRequest>().ToDictionary(_ => _.Key);
        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ReadEventRanges(() =>
        {
            reading.TrySetResult();
            return resume.Task;
        });

        var first = laterPartitionFirst
            ? Recover(requests[partition], 45UL)
            : Recover(requests[other_partition], _undelivered);
        await Task.WhenAny(first, reading.Task);
        var second = laterPartitionFirst
            ? Recover(requests[other_partition], _undelivered)
            : Recover(requests[partition], 45UL);
        resume.SetResult();
        await Task.WhenAll(first, second);

        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(44));
        IsFailed(partition).ShouldBeFalse();
        IsFailed(other_partition).ShouldBeFalse();

        Task Recover(RetryFailedPartitionRequest request, EventSequenceNumber through) =>
            _observer.FailedPartitionRecovered(request.Key, through, through, request.EpisodeId, request.DeferralId, request.FromSequenceNumber, request.RecoveryToken);
    }
}
