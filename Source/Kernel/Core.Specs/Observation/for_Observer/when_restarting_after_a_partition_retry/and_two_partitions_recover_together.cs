// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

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
        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ReadEventRanges(() =>
        {
            reading.TrySetResult();
            return resume.Task;
        });

        var first = laterPartitionFirst
            ? _observer.FailedPartitionRecovered(partition, 45UL)
            : _observer.FailedPartitionRecovered(other_partition, _undelivered);
        await Task.WhenAny(first, reading.Task);
        var second = laterPartitionFirst
            ? _observer.FailedPartitionRecovered(other_partition, _undelivered)
            : _observer.FailedPartitionRecovered(partition, 45UL);
        resume.SetResult();
        await Task.WhenAll(first, second);

        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(44));
        IsFailed(partition).ShouldBeFalse();
        IsFailed(other_partition).ShouldBeFalse();
    }
}
