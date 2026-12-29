// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Moq;
using Orleans.TestKit.Reminders;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_retry_from_before_a_restart_succeeds_without_the_first_failure : given.an_observer_with_subscription
{
    const string Partition = "SomePartition";
    string _reminderName;
    IGrainReminder _originalWakeup;
    IGrainReminder? _wakeupAfterWriteFault;
    TestReminder? _nextWakeup;
    TestReminder? _wakeupAfterRepeatedTicks;
    int _startsWhileRunning;
    bool _wakeupConsumed;

    async Task Establish()
    {
        var failure = new FailedPartition { Partition = (Key)Partition, Attempts = [new() { SequenceNumber = 42UL }, new() { SequenceNumber = 44UL }] };
        _failedPartitionsState.Partitions = [failure];
        _reminderName = Observer.PartitionReminderName(failure.Id);
        _originalWakeup = await _observer.RegisterOrUpdateReminder(_reminderName, TimeSpan.FromSeconds(2), TimeSpan.FromMinutes(1));
        var runningJob = given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        runningJob.Status = JobStatus.Running;
        runningJob.Request = ((RetryFailedPartitionRequest)runningJob.Request) with { FromSequenceNumber = 44UL };
        HasOutstandingJobs(runningJob);

        await _observer.FailedPartitionRecovered(Partition, 44UL, 44UL, retryStart: 44UL);
        var writes = 0;
        _silo.ReminderRegistry.Mock.Setup(registry => registry.RegisterOrUpdateReminder(
                It.IsAny<GrainId>(), _reminderName, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
            .Returns(() => ++writes == 1
                ? Task.FromException<IGrainReminder>(new InvalidOperationException("Backoff reminder write failed"))
                : Task.FromResult(Substitute.For<IGrainReminder>()));
    }

    async Task Because()
    {
        await TickIfScheduled();
        _wakeupAfterWriteFault = await _observer.GetReminder(_reminderName);
        await TickIfScheduled();
        _nextWakeup = (TestReminder?)await _observer.GetReminder(_reminderName);
        for (var tick = 0; tick < 10; tick++)
        {
            await TickIfScheduled();
        }
        _wakeupAfterRepeatedTicks = (TestReminder?)await _observer.GetReminder(_reminderName);
        _startsWhileRunning = RetryStarts().Count();

        HasOutstandingJobs();
        await TickIfScheduled();
        _wakeupConsumed = await _observer.GetReminder(_reminderName) is null;
        await _observer.FailedPartitionRecovered(Partition, 44UL, 44UL, retryStart: 42UL, recoveryToken: RetryStarts().LastOrDefault()?.RecoveryToken);
        await TickIfScheduled();
    }

    [Fact] void should_not_start_another_retry_while_the_older_retry_is_listed() => _startsWhileRunning.ShouldEqual(0);
    [Fact] async Task should_not_resume_or_delete_the_running_retry()
    {
        await _jobsManager.DidNotReceive().Resume(Arg.Any<JobId>());
        await _jobsManager.DidNotReceive().Delete(Arg.Any<JobId>());
    }

    [Fact] void should_keep_the_periodic_row_when_the_backoff_write_fails() => ReferenceEquals(_originalWakeup, _wakeupAfterWriteFault).ShouldBeTrue();
    [Fact] void should_delay_the_next_retry_while_the_older_job_is_running() => (_nextWakeup!.DueTime > TimeSpan.Zero).ShouldBeTrue();
    [Fact] void should_cap_the_delay_after_repeated_obsolete_ticks() => _wakeupAfterRepeatedTicks!.DueTime.ShouldEqual(TimeSpan.FromMinutes(5));
    [Fact] void should_start_one_retry_that_covers_the_failure() => RetryStarts().Single().FromSequenceNumber.ShouldEqual(new EventSequenceNumber(42));
    [Fact] void should_stop_waking_once_the_covering_retry_owns_the_failure() => _wakeupConsumed.ShouldBeTrue();
    [Fact] void should_clear_the_failure_after_the_covering_retry() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();

    IEnumerable<RetryFailedPartitionRequest> RetryStarts() => _jobsManager.ReceivedCalls()
        .SelectMany(call => call.GetArguments()).OfType<RetryFailedPartitionRequest>();

    async Task TickIfScheduled()
    {
        if (await _observer.GetReminder(_reminderName) is { } reminder)
        {
            await _observer.ReceiveReminder(reminder.ReminderName, default);
        }
    }
}
