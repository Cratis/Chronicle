// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Branches.for_BranchCatalogStorage;

[Collection(MongoDBCollection.Name)]
public class when_clearing_a_stale_pending_removal(MongoDBFixture fixture) : given.a_catalog_with_rehearsals_and_branches(fixture)
{
    BranchDescriptor _merged = default!;

    Task Establish()
    {
        _merged = _firstSimulation with { Status = BranchStatus.Merged, StorageRemovalPending = true, LastChanged = _firstSimulation.LastChanged.AddSeconds(1) };
        return _storage.Save(_merged);
    }

    Task Because() => _storage.ClearStorageRemovalPending(_merged.Name, _merged.Id, _firstSimulation.LastChanged);

    [Fact] async Task should_keep_the_newer_removal_pending() => (await _storage.GetStorageRemovalPending()).ShouldContainOnly(_merged);
}
