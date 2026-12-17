// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Moq;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_recording_a_merge;

public class of_a_rehearsal_without_a_sweep_reminder : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");
    bool? _pendingAtReminderRegistration;

    async Task Establish()
    {
        var rehearsal = await _catalog.RegisterRehearsal("Staging", true);
        _silo.ReminderRegistry.Mock
            .Setup(registry => registry.RegisterOrUpdateReminder(It.IsAny<GrainId>(), BranchCatalog.SweepReminderName, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
            .Returns(async () =>
            {
                _pendingAtReminderRegistration = (await _storage.Get(rehearsal.Name, rehearsal.Id))?.StorageRemovalPending;
                return Mock.Of<IGrainReminder>();
            });
    }

    Task Because() => _catalog.RecordMerge(_scope, 2);

    [Fact] void should_register_the_sweep_before_saving_pending_removal() => _pendingAtReminderRegistration.ShouldEqual(false);
}
