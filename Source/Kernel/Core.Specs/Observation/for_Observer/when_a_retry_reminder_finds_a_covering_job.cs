// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_retry_reminder_finds_a_covering_job : given.an_observer_with_subscription
{
    const string Partition = "partition";
    string _reminderName;

    async Task Establish()
    {
        var failure = new FailedPartition { Partition = (Key)Partition, Attempts = [new() { SequenceNumber = 42UL }] };
        _failedPartitionsState.Partitions = [failure];
        _reminderName = Observer.PartitionReminderName(failure.Id);
        await _observer.RegisterOrUpdateReminder(_reminderName, TimeSpan.FromSeconds(2), TimeSpan.FromMinutes(1));
        var job = given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        job.Status = JobStatus.Running;
        job.Request = ((RetryFailedPartitionRequest)job.Request) with { FromSequenceNumber = 42UL };
        HasOutstandingJobs(job);
    }

    async Task Because() => await _observer.ReceiveReminder(_reminderName, default);

    [Fact] async Task should_release_the_wakeup() => (await _observer.GetReminder(_reminderName)).ShouldBeNull();
    [Fact] async Task should_not_start_a_replacement() => await _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
    [Fact] void should_not_rearm_the_wakeup() => _silo.ReminderRegistry.Mock.Verify(
        registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), _reminderName, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()),
        Times.Once);
}
