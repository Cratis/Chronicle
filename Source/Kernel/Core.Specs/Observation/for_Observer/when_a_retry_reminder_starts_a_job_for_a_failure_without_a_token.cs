// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_retry_reminder_starts_a_job_for_a_failure_without_a_token : given.an_observer_with_subscription
{
    const string Partition = "partition";
    string _reminderName;

    async Task Establish()
    {
        var failure = new FailedPartition { Partition = (Key)Partition, Attempts = [new() { SequenceNumber = 42UL }] };
        _failedPartitionsState.Partitions = [failure];
        _reminderName = Observer.PartitionReminderName(failure.Id);
        await _observer.RegisterOrUpdateReminder(_reminderName, TimeSpan.FromSeconds(2), TimeSpan.FromMinutes(1));
    }

    async Task Because() => await _observer.ReceiveReminder(_reminderName, default);

    [Fact] async Task should_start_one_job() => await _jobsManager.Received(1).Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
    [Fact] async Task should_release_the_wakeup() => (await _observer.GetReminder(_reminderName)).ShouldBeNull();
}
