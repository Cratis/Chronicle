// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchStorageRemover.when_removing;

public class and_the_rehearsal_ends_again : given.a_branch_storage_remover
{
    readonly BranchDescriptor _newEnding = _rehearsal with { LastChanged = _rehearsal.LastChanged.AddSeconds(1) };

    void Establish() => _namespaceRemover.Remove("shop", _scope.ScopedNamespace).Returns(_ => _catalog.Save(_newEnding));

    Task Because() => _remover.Remove("shop", _scope);

    [Fact] async Task should_leave_the_newer_removal_pending() => (await _catalog.GetStorageRemovalPending()).ShouldContainOnly(_newEnding);
}
