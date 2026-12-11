// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Branches.for_BranchTombstoneStorage;

[Collection(MongoDBCollection.Name)]
public class when_recording_tombstones(MongoDBFixture fixture) : Specification
{
    static readonly BranchSuffix _staging = BranchSuffix.For(new RehearsalName("Staging"));
    static readonly BranchSuffix _branch = BranchSuffix.For(new BranchId("run-1"));
    IMongoDatabase _database = default!;
    BranchTombstoneStorage _storage = default!;
    bool _removedInStaging;
    bool _removedInTheBranch;
    bool _restored;
    IReadOnlySet<string> _all = default!;
    IReadOnlySet<string> _afterClearing = default!;
    IReadOnlySet<string> _otherContainer = default!;

    async Task Establish()
    {
        _database = new MongoClient(fixture.ConnectionString).GetDatabase(MongoDBSpecDatabaseNames.New());
        _storage = new(_database.GetCollection<BsonDocument>(WellKnownCollectionNames.BranchTombstones));
        await _storage.Add(_staging, "orders", "a");
        await _storage.Add(_staging, "orders", "a");
        await _storage.Add(_staging, "orders", "b");
        await _storage.Add(_staging, "customers", "c");
    }

    async Task Because()
    {
        _removedInStaging = await _storage.Contains(_staging, "orders", "a");
        _removedInTheBranch = await _storage.Contains(_branch, "orders", "a");
        await _storage.Remove(_staging, "orders", "b");
        _restored = !await _storage.Contains(_staging, "orders", "b");
        _all = await _storage.GetAll(_staging, "orders");
        await _storage.Clear(_staging, "orders");
        _afterClearing = await _storage.GetAll(_staging, "orders");
        _otherContainer = await _storage.GetAll(_staging, "customers");
    }

    [Fact] void should_know_an_instance_was_removed() => _removedInStaging.ShouldBeTrue();
    [Fact] void should_keep_tombstones_of_rehearsals_and_branches_apart() => _removedInTheBranch.ShouldBeFalse();
    [Fact] void should_forget_a_restored_instance() => _restored.ShouldBeTrue();
    [Fact] void should_hold_each_key_once() => _all.ShouldContainOnly("a");
    [Fact] void should_clear_the_container() => _afterClearing.ShouldBeEmpty();
    [Fact] void should_leave_other_containers_alone() => _otherContainer.ShouldContainOnly("c");

    Task Destroy() => _database.Client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
}
