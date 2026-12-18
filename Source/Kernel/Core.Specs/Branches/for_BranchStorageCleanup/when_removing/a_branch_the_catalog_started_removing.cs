// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchStorageCleanup.when_removing;

public class a_branch_the_catalog_started_removing : given.a_branch_storage_cleanup
{
    async Task Establish()
    {
        await MarkBranchPendingRemoval();
        await _cleanup.StartRemoving(_branch);
    }

    Task Because() => _cleanup.Remove(_branch);

    [Fact] void should_delete_what_it_stored_only_once() => _storageRemover.Received(1).Remove("shop", _branch);
}
