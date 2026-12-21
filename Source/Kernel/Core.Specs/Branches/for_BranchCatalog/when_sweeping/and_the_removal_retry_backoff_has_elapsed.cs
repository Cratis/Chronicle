// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_sweeping;

public class and_the_removal_retry_backoff_has_elapsed : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");

    async Task Establish()
    {
        await _catalog.RegisterRehearsal("Staging", true);
        await _catalog.RecordMerge(_scope, 2);
        _clock.Now = _started.AddMinutes(5);
        await _catalog.Sweep();
        _clock.Now = _started.AddMinutes(10);
    }

    Task Because() => _catalog.Sweep();

    [Fact] Task should_send_the_retry_again() => _storageCleanup.Received(2).StartRemoving(_scope);
}
