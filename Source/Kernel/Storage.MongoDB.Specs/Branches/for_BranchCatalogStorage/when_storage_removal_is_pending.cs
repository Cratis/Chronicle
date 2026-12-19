// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Branches.for_BranchCatalogStorage;

[Collection(MongoDBCollection.Name)]
public class when_storage_removal_is_pending(MongoDBFixture fixture) : given.a_catalog_with_rehearsals_and_branches(fixture)
{
    BranchDescriptor _merged = default!;
    BranchDescriptor? _beforeClear;
    BranchDescriptor? _afterClear;
    IEnumerable<BranchDescriptor> _pending = default!;

    async Task Establish()
    {
        _merged = _firstSimulation with { Status = BranchStatus.Merged, StorageRemovalPending = true };
        await _storage.Save(_merged);
    }

    async Task Because()
    {
        _beforeClear = await _storage.Get(_merged.Name, _merged.Id);
        _pending = await _storage.GetStorageRemovalPending();
        await _storage.ClearStorageRemovalPending(_merged.Name, _merged.Id, _beforeClear!.LastChanged);
        _afterClear = await _storage.Get(_merged.Name, _merged.Id);
    }

    [Fact] void should_round_trip_the_pending_flag() => _beforeClear.ShouldEqual(_merged);
    [Fact] void should_only_find_the_entry_pending_removal() => _pending.ShouldContainOnly(_merged);
    [Fact] void should_only_change_the_pending_flag_when_clearing_it() => _afterClear.ShouldEqual(_merged with { StorageRemovalPending = false });
}
