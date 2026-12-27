// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_manually_starting_partition_recovery;

public class and_another_attempt_fails_during_the_job_lookup : for_Observer.given.a_failure_that_changes_during_the_retry_job_lookup
{
    IGrainReminder? _reminderAfterFirstTry;

    async Task Because()
    {
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        _reminderAfterFirstTry = await _observer.GetReminder(ReminderName);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
    }

    [Fact] void should_have_changed_the_token_during_lookup() => (_tokenDuringLookup is not null && _tokenDuringLookup != _oldToken).ShouldBeTrue();
    [Fact] void should_not_start_a_retry_with_the_old_token() => StartedTokens.ShouldNotContain(_oldToken);
    [Fact] void should_leave_a_retry_reminder_after_the_failure_changes() => _reminderAfterFirstTry.ShouldNotBeNull();
    [Fact] void should_start_the_next_retry_with_the_current_token() => StartedTokens.Last().ShouldEqual(_tokenDuringLookup);
}
