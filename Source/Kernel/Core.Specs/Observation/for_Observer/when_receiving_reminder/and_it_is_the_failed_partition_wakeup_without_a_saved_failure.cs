// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.Jobs;
using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_receiving_reminder;

public class and_it_is_the_failed_partition_wakeup_without_a_saved_failure : given.an_observer_with_subscription
{
    IGrainReminder _wakeup;

    async Task Establish() => _wakeup = await _observer.RegisterOrUpdateReminder(Observer.FailedPartitionWakeupReminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

    async Task Because() => await _observer.ReceiveReminder(Observer.FailedPartitionWakeupReminderName, default);

    [Fact] void should_not_register_a_retry() => _silo.ReminderRegistry.Mock.Verify(_ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), It.Is<string>(name => name.StartsWith("cp:", StringComparison.Ordinal)), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()), Times.Never);
    [Fact] void should_not_start_a_retry_job() => _jobsManager.DidNotReceive().Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>());
    [Fact] void should_release_the_wakeup() => _silo.ReminderRegistry.Mock.Verify(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), _wakeup), Times.Once);
}
