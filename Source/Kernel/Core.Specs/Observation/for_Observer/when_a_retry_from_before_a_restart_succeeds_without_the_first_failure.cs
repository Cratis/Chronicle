// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// A retry that was running when the server stopped continues without asking the observer. While it runs no other retry
/// starts, so its report has to schedule the one that covers the first failure.
/// </summary>
public class when_a_retry_from_before_a_restart_succeeds_without_the_first_failure : given.an_observer_with_subscription
{
    const string Partition = "SomePartition";
    FailedPartition _failure;
    JobState _runningJob;
    int _startsWhileRunning;
    int _remindersAfterReport;

    void Establish()
    {
        _failure = new() { Partition = (Key)Partition, Attempts = [new() { SequenceNumber = 42UL }, new() { SequenceNumber = 44UL }] };
        _failedPartitionsState.Partitions = [_failure];
        _runningJob = given.stopped_retry_jobs.Prepared(_observerKey, Partition);
        _runningJob.Status = JobStatus.Running;
        _runningJob.Request = ((RetryFailedPartitionRequest)_runningJob.Request) with { FromSequenceNumber = 44UL };
        HasOutstandingJobs(_runningJob);
        _jobsManager.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
    }

    async Task Because()
    {
        await _observer.ReceiveReminder(Partition, default);
        _startsWhileRunning = RetryStarts().Count;
        var remindersBefore = Reminders();

        await _observer.FailedPartitionRecovered(Partition, 44UL, 44UL, retryStart: 44UL);
        _remindersAfterReport = Reminders() - remindersBefore;

        HasOutstandingJobs();
        await _observer.ReceiveReminder(Partition, default);
    }

    [Fact] void should_not_start_another_retry_while_it_runs() => _startsWhileRunning.ShouldEqual(0);
    [Fact] void should_schedule_the_next_retry_when_it_reports() => _remindersAfterReport.ShouldEqual(1);
    [Fact] void should_start_the_next_retry_from_the_first_failure() => RetryStarts().Single().FromSequenceNumber.ShouldEqual(new EventSequenceNumber(42));

    List<RetryFailedPartitionRequest> RetryStarts() => _jobsManager.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == "Start")
        .SelectMany(call => call.GetArguments())
        .OfType<RetryFailedPartitionRequest>()
        .ToList();

    int Reminders() => _silo.ReminderRegistry.Mock.Invocations
        .Count(_ => _.Method.Name == "RegisterOrUpdateReminder" && (string)_.Arguments[1] == Observer.PartitionReminderName(_failure.Id));
}
