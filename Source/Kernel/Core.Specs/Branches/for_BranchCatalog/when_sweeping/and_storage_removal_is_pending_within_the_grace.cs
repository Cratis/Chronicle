// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_sweeping;

public class and_storage_removal_is_pending_within_the_grace : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");

    async Task Establish()
    {
        await _catalog.RegisterRehearsal("Staging", true);
        await _catalog.RecordMerge(_scope, 2);
        _clock.Now = _started.AddMinutes(4);
    }

    Task Because() => _catalog.ReceiveReminder(BranchCatalog.SweepReminderName, default);

    [Fact] Task should_not_retry_yet() => _storageCleanup.DidNotReceive().StartRemoving(_scope);
}
