// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Moq;
using Orleans.TestKit.Reminders;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

public class and_the_server_stops_after_an_older_retry_succeeded : for_Observer.given.a_partition_replay_of_a_failed_partition
{
    string _retryReminder;
    TestReminderRegistry _reminders;
    bool _retryWritesUnavailable;
    bool _sharedWakeupSurvivedFailedRepair;
    bool _canonicalBeforeSharedRelease;
    bool _sharedWakeupReleased;
    bool _retryReminderSurvivedUnavailableTarget;
    FailedPartition _savedFailure;
    bool _retryReminderConsumed;
    bool _failurePresentBeforeSuccess;
    RetryFailedPartitionRequest _coveringRetry;
    Exception? _completionError;

    async Task Establish()
    {
        await ReportReplayFailure();
        await _observer.PartitionReplayed(Partition, 2UL, EventSequenceNumber.Unavailable, [], null, _replay);
        _retryReminder = Observer.PartitionReminderName(_failedPartitionsStorage.State.Partitions.Single().Id);

        // An older activation could consume the row before finding the older retry still running.
        await _observer.UnregisterReminder((await _observer.GetReminder(_retryReminder))!);
        _retryWritesUnavailable = true;
        _reminders = _silo.ReminderRegistry;
        _reminders.Mock.Setup(registry => registry.RegisterOrUpdateReminder(
                It.IsAny<GrainId>(), _retryReminder, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
            .Returns(() => _retryWritesUnavailable
                ? Task.FromException<IGrainReminder>(new InvalidOperationException("Retry reminder storage unavailable"))
                : Task.FromResult(Substitute.For<IGrainReminder>()));
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        _completionError = await Catch.Exception(() => _observer.FailedPartitionRecovered(
            Partition, 9UL, 9UL, retryStart: _retry.FromSequenceNumber, recoveryToken: _retry.RecoveryToken));
        await Crash(keepReminders: true);
        _savedFailure = _failedPartitionsStorage.State.Partitions.Single();
        await TickIfScheduled(Observer.FailedPartitionWakeupReminderName);
        _sharedWakeupSurvivedFailedRepair = await _observer.GetReminder(Observer.FailedPartitionWakeupReminderName) is not null;

        _retryWritesUnavailable = false;
        if (await _observer.GetReminder(Observer.FailedPartitionWakeupReminderName) is { } shared)
        {
            _reminders.Mock.Setup(_ => _.UnregisterReminder(It.IsAny<GrainId>(), shared)).Returns(async () =>
                _canonicalBeforeSharedRelease = await _observer.GetReminder(_retryReminder) is not null);
        }
        await TickIfScheduled(Observer.FailedPartitionWakeupReminderName);
        _sharedWakeupReleased = await _observer.GetReminder(Observer.FailedPartitionWakeupReminderName) is null;
        await TickIfScheduled(_retryReminder);
        _retryReminderSurvivedUnavailableTarget = await _observer.GetReminder(_retryReminder) is not null;

        // Supply the delivery target only. Unlike Subscribe, this does not start a recovery sweep.
        _observer.SetSubscription(subscription);
        await TickIfScheduled(_retryReminder);
        _retryReminderConsumed = await _observer.GetReminder(_retryReminder) is null;
        _coveringRetry = RetryStarts().Single();
        _failurePresentBeforeSuccess = _failedPartitionsStorage.State.Partitions.Any(_ => _.Id == _savedFailure.Id);

        // Model the matching job reporting that it handled the first pending event. This fixture does not execute the job step.
        await _observer.FailedPartitionRecovered(
            Partition,
            _coveringRetry.FromSequenceNumber,
            _coveringRetry.FromSequenceNumber,
            _coveringRetry.EpisodeId,
            _coveringRetry.DeferralId,
            _coveringRetry.FromSequenceNumber,
            _coveringRetry.RecoveryToken);

        // A tick already queued before the row was removed can arrive after the failure is resolved.
        await _observer.ReceiveReminder(_retryReminder, default);
    }

    [Fact] void should_complete_the_handoff_despite_the_failed_canonical_write() => _completionError.ShouldBeNull();
    [Fact] void should_keep_the_shared_wakeup_after_restart_and_failed_repair() => _sharedWakeupSurvivedFailedRepair.ShouldBeTrue();
    [Fact] void should_persist_the_canonical_row_before_deleting_the_shared_wakeup() => _canonicalBeforeSharedRelease.ShouldBeTrue();
    [Fact] void should_release_the_shared_wakeup_after_repair() => _sharedWakeupReleased.ShouldBeTrue();
    [Fact] void should_keep_the_retry_wakeup_while_the_target_is_unavailable() => _retryReminderSurvivedUnavailableTarget.ShouldBeTrue();
    [Fact] void should_retry_from_the_first_pending_event_with_the_saved_scope()
    {
        _coveringRetry.FromSequenceNumber.ShouldEqual(new EventSequenceNumber(3));
        _coveringRetry.RecoveryToken.ShouldEqual(_savedFailure.RetryStart?.Token);
        _coveringRetry.ReplayEpoch.ShouldEqual(_savedFailure.ReplayEpoch);
        _coveringRetry.ReplayUpTo.ShouldEqual(_savedFailure.ReplayUpTo);
    }

    [Fact] void should_consume_the_retry_reminder_once_a_job_owns_it() => _retryReminderConsumed.ShouldBeTrue();
    [Fact] void should_keep_the_failure_until_the_covering_retry_reports_success() => _failurePresentBeforeSuccess.ShouldBeTrue();
    [Fact] void should_clear_the_failure_after_matching_success() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    [Fact] void should_not_start_another_retry_for_a_late_tick() => RetryStarts().Count().ShouldEqual(1);

    IEnumerable<RetryFailedPartitionRequest> RetryStarts() => _jobsManager.ReceivedCalls()
        .SelectMany(call => call.GetArguments())
        .OfType<RetryFailedPartitionRequest>();

    async Task TickIfScheduled(string name)
    {
        if (await _observer.GetReminder(name) is { } reminder)
        {
            await _observer.ReceiveReminder(reminder.ReminderName, default);
        }
    }
}
