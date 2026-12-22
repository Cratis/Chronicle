// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_sweeping;

public class and_the_pending_removal_has_a_new_last_changed : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");

    async Task Establish()
    {
        await _catalog.RegisterRehearsal("Staging", true);
        var merged = await _catalog.RecordMerge(_scope, 2);
        _clock.Now = _started.AddMinutes(5);
        await _catalog.Sweep();
        _clock.Now = _started.AddMinutes(10);
        await _catalog.Sweep();
        _storageCleanup.ClearReceivedCalls();

        var newLastChanged = _started.AddMinutes(11);
        await _storage.Save(merged with { LastChanged = newLastChanged });
        _clock.Now = newLastChanged.AddMinutes(5);
    }

    Task Because() => _catalog.Sweep();

    [Fact] Task should_retry_the_new_removal_at_the_grace() => _storageCleanup.Received(1).StartRemoving(_scope);
}
