// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Moq;

namespace Cratis.Chronicle.Observation.for_Observer.when_clearing_failed_partitions;

public class and_the_partition_key_matches_a_webhook_reactivation_reminder : given.an_observer
{
    readonly string _reminderName = $"webhook-reactivate:{Guid.NewGuid():N}";
    IGrainReminder _reactivationReminder;

    async Task Establish()
    {
        _reactivationReminder = await _observer.RegisterOrUpdateReminder(_reminderName, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        await _observer.PartitionFailed(_reminderName, 12UL, ["Failure"], "Stack");
    }

    async Task Because() => await _observer.ClearFailedPartitions();

    [Fact] void should_keep_the_reactivation_reminder() => _silo.ReminderRegistry.Mock.Verify(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), _reactivationReminder), Times.Never);
}
