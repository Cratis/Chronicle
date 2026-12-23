// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_receiving_reminder;

public class and_it_is_the_failed_partition_wakeup_with_a_lost_catch_up : given.a_lost_catch_up_and_a_retryable_failure
{
    async Task Establish() => await _observer.RegisterOrUpdateReminder(Observer.FailedPartitionWakeupReminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

    async Task Because() => await _observer.ReceiveReminder(Observer.FailedPartitionWakeupReminderName, default);

    [Fact] async Task should_not_schedule_a_retry_of_the_lost_catch_up() => (await RetryReminderOf(LostPartition)).ShouldBeNull();
    [Fact] async Task should_schedule_a_retry_of_the_other_partition() => (await RetryReminderOf(RetryablePartition)).ShouldNotBeNull();
    [Fact] void should_keep_the_lost_catch_up_as_a_failure() => FailureOf(LostPartition).ShouldNotBeNull();
    [Fact] async Task should_release_the_shared_wakeup() => (await _observer.GetReminder(Observer.FailedPartitionWakeupReminderName)).ShouldBeNull();
}
