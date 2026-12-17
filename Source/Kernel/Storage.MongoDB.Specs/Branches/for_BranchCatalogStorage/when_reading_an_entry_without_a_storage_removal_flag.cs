// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Branches.for_BranchCatalogStorage;

[Collection(MongoDBCollection.Name)]
public class when_reading_an_entry_without_a_storage_removal_flag(MongoDBFixture fixture) : given.a_catalog_with_rehearsals_and_branches(fixture)
{
    BranchDescriptor? _result;

    async Task Establish()
    {
        var document = BranchCatalogDocument.Encode(_discardedSimulation);
        document.Remove(BranchCatalogDocument.StorageRemovalPendingField);
        await _storage.Delete(_discardedSimulation.Name, _discardedSimulation.Id);
        await _collection.InsertOneAsync(document);
    }

    async Task Because() => _result = await _storage.Get(_discardedSimulation.Name, _discardedSimulation.Id);

    [Fact] void should_read_the_entry_as_not_pending_removal() => _result.ShouldEqual(_discardedSimulation);
}
