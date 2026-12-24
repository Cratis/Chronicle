// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered;

public class and_older_retries_succeed_for_a_lost_catch_up_and_another_partition : for_Observer.given.a_lost_catch_up_and_a_retryable_failure
{
    async Task Because()
    {
        await _observer.FailedPartitionRecovered(LostPartition, 42UL, 42UL, retryStart: 42UL, recoveryToken: Guid.NewGuid());
        await _observer.FailedPartitionRecovered(RetryablePartition, 42UL, 42UL, retryStart: 42UL, recoveryToken: Guid.NewGuid());
    }

    [Fact] async Task should_not_schedule_a_retry_of_the_lost_catch_up() => (await RetryReminderOf(LostPartition)).ShouldBeNull();
    [Fact] async Task should_schedule_a_retry_of_the_other_partition() => (await RetryReminderOf(RetryablePartition)).ShouldNotBeNull();
    [Fact] void should_keep_the_lost_catch_up_as_a_failure() => FailureOf(LostPartition).ShouldNotBeNull();
}
