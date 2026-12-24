// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_retry_reminder_is_rescheduled_during_acquisition : given.an_observer_with_subscription
{
    const string Partition = "partition";
    readonly TaskCompletionSource _starting = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<Result<JobId, StartJobError>> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    string _reminderName;
    IGrainReminder _replacement;

    async Task Establish()
    {
        await _observer.PartitionFailed(Partition, 42UL, ["failure"], string.Empty);
        _reminderName = Observer.PartitionReminderName(_failedPartitionsState.Partitions.Single().Id);
        _jobsManager.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>()).Returns(_ =>
        {
            _starting.SetResult();
            return _started.Task;
        });
    }

    async Task Because()
    {
        var tick = _observer.ReceiveReminder(_reminderName, default);
        await _starting.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        try
        {
            await _observer.FailedPartitionNotRecovered(Partition).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
            _replacement = await _observer.GetReminder(_reminderName) ?? throw new InvalidOperationException("The reminder was not refreshed.");
        }
        finally
        {
            _started.SetResult(Result<JobId, StartJobError>.Success(JobId.New()));
        }
        await tick.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] async Task should_not_consume_the_refreshed_row_for_the_same_episode() => ReferenceEquals(await _observer.GetReminder(_reminderName), _replacement).ShouldBeTrue();
}
