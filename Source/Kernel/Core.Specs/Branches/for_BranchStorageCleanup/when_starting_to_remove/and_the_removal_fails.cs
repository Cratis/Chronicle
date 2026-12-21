// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchStorageCleanup.when_starting_to_remove;

public class and_the_removal_fails : given.a_branch_storage_cleanup
{
    Exception? _error;

    async Task Establish()
    {
        await MarkBranchPendingRemoval();
        _storageRemover.Remove("shop", _branch).Returns(Task.FromException(new BranchStorageRemovalFailed(_branch.ScopedNamespace.Value, [new InvalidOperationException()])));
    }

    async Task Because() => _error = await Catch.Exception(() => _cleanup.StartRemoving(_branch));

    [Fact] void should_not_throw_from_background_removal() => _error.ShouldBeNull();
    [Fact] Task should_have_attempted_to_remove_the_storage() => _storageRemover.Received(1).Remove("shop", _branch);
}
