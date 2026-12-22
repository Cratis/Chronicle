// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchStorageCleanup.when_starting_to_remove;

public class a_merged_rehearsal_no_longer_pending_removal : given.a_branch_storage_cleanup
{
    Task Establish() => _catalog.Save(BranchDescriptor.ForRehearsal("Staging", true, DateTimeOffset.UnixEpoch)
        with { Status = BranchStatus.Merged });

    Task Because() => _cleanup.StartRemoving(_rehearsal);

    [Fact] Task should_not_delete_the_merged_rehearsal_storage() => _storageRemover.DidNotReceive().Remove("shop", _rehearsal);
}
