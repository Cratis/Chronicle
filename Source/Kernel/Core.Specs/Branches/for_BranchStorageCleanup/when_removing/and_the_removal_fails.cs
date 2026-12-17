// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchStorageCleanup.when_removing;

public class and_the_removal_fails : given.a_branch_storage_cleanup
{
    Exception? _error;

    async Task Establish()
    {
        _storageRemover.Remove("shop", _branch).Returns(
            Task.FromException(new BranchStorageRemovalFailed(_branch.ScopedNamespace.Value, [new InvalidOperationException()])),
            Task.CompletedTask);
        _error = await Catch.Exception(() => _cleanup.Remove(_branch));
    }

    Task Because() => _cleanup.Remove(_branch);

    [Fact] void should_report_the_first_failure() => _error.ShouldBeOfExactType<BranchStorageRemovalFailed>();
    [Fact] Task should_retry_the_removal() => _storageRemover.Received(2).Remove("shop", _branch);
}
