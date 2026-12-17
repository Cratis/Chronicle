// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchStorageCleanup.when_removing;

public class a_rehearsal_not_pending_removal : given.a_branch_storage_cleanup
{
    Exception? _error;

    Task Establish() => _catalog.Save(BranchDescriptor.ForRehearsal("Staging", true, DateTimeOffset.UnixEpoch));

    async Task Because() => _error = await Catch.Exception(() => _cleanup.Remove(_rehearsal));

    [Fact] void should_refuse_destructive_discard() => _error.ShouldBeOfExactType<NotSupportedException>();
    [Fact] Task should_not_delete_the_rehearsal() => _storageRemover.DidNotReceive().Remove("shop", _rehearsal);
}
