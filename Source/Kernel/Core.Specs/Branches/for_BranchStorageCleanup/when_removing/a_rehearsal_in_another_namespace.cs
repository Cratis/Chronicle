// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchStorageCleanup.when_removing;

public class a_rehearsal_in_another_namespace : given.a_branch_storage_cleanup
{
    static readonly BranchScope _other = BranchScope.ForRehearsal("tenant-b", "Staging");
    Exception? _error;

    Task Establish() => _catalog.Save(BranchDescriptor.ForRehearsal("Staging", true, DateTimeOffset.UnixEpoch)
        with { Status = BranchStatus.Merged, StorageRemovalPending = true });

    async Task Because() => _error = await Catch.Exception(() => _cleanup.Remove(_other));

    [Fact] void should_refuse_to_remove_another_namespace_s_storage() => _error.ShouldBeOfExactType<NotSupportedException>();
    [Fact] Task should_not_delete_the_other_rehearsal() => _storageRemover.DidNotReceive().Remove("shop", _other);
}
