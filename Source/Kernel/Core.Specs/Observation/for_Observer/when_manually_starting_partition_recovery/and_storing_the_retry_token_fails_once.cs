// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_storing_the_retry_token_fails_once : for_Observer.given.a_legacy_failure_with_a_retry_token_write_to_reject
{
    bool _startedOnFirstTry;
    IGrainReminder? _reminderAfterFirstTry;

    void Establish() => RejectFirstWrite(() => new IOException());

    async Task Because()
    {
        await Catch.Exception(() => _observer.TryStartRecoverJobForFailedPartition(Partition));
        _startedOnFirstTry = _jobsManager.ReceivedCalls().Any(call => call.GetArguments().OfType<RetryFailedPartitionRequest>().Any());
        _reminderAfterFirstTry = await _observer.GetReminder(ReminderName);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    [Fact] void should_have_reached_the_failing_write() => _writeThrew.ShouldBeTrue();
    [Fact] void should_not_start_a_job_on_the_first_try() => _startedOnFirstTry.ShouldBeFalse();
    [Fact] void should_leave_a_retry_reminder_after_the_failed_write() => _reminderAfterFirstTry.ShouldNotBeNull();
    [Fact] void should_start_the_next_retry_with_the_stored_token() => _started.RecoveryToken.ShouldEqual(_storedToken);
}
