// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Moq;
using Orleans.Runtime;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_sweeping;

public class and_storage_removal_is_pending : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");

    async Task Establish()
    {
        await _catalog.RegisterRehearsal("Staging", true);
        await _catalog.RecordMerge(_scope, 2);
        _clock.Now = _started.AddMinutes(5);
    }

    Task Because() => _catalog.ReceiveReminder(BranchCatalog.SweepReminderName, default);

    [Fact] Task should_retry_the_removal() => _storageCleanup.Received(1).StartRemoving(_scope);
    [Fact] void should_keep_the_reminder_without_any_leases() => _silo.ReminderRegistry.Mock.Verify(registry => registry.UnregisterReminder(It.IsAny<GrainId>(), It.IsAny<IGrainReminder>()), Times.Never);
}
