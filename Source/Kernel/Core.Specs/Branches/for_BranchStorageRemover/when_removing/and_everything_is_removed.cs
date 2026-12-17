// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_BranchStorageRemover.when_removing;

public class and_everything_is_removed : given.a_branch_storage_remover
{
    Task Because() => _remover.Remove("shop", _scope);

    [Fact] async Task should_clear_pending_removal() => (await _catalog.Get(_rehearsal.Name, _rehearsal.Id)).ShouldEqual(_rehearsal with { StorageRemovalPending = false });
}
