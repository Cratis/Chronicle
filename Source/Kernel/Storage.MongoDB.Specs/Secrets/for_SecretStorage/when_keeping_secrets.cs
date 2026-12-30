// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Secrets;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Secrets.for_SecretStorage;

[Collection(MongoDBCollection.Name)]
public class when_keeping_secrets(MongoDBFixture fixture) : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    MongoClient _client;
    SecretStorage _storage;
    SecretRecord _replaced;
    IEnumerable<SecretRecord> _global;
    IEnumerable<SecretRecord> _orders;
    IEnumerable<SecretRecord> _other;
    bool _removed;
    bool _removedAgain;
    SecretRecord _afterRemoval;

    void Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        var mongoDatabase = _client.GetDatabase(_databaseName);
        var database = Substitute.For<IDatabase>();
        database.GetCollection<SecretDocument>(WellKnownCollectionNames.Secrets).Returns(mongoDatabase.GetCollection<SecretDocument>(WellKnownCollectionNames.Secrets));
        _storage = new SecretStorage(database);
    }

    async Task Because()
    {
        await _storage.Save(new("", "", "api-key", "first", _now));
        await _storage.Save(new("", "", "api-key", "second", _now));
        await _storage.Save(new("orders", "", "api-key", "store", _now));
        await _storage.Save(new("orders", "tenant-a", "api-key", "namespace", _now));
        await _storage.Save(new("billing", "", "other", "billing", _now));
        _replaced = await _storage.Get("", "", "api-key");
        _global = await _storage.GetGlobal();
        _orders = await _storage.GetForEventStore("orders");
        _other = await _storage.GetForEventStore("billing");
        _removed = await _storage.Remove("orders", "tenant-a", "api-key");
        _removedAgain = await _storage.Remove("orders", "tenant-a", "api-key");
        _afterRemoval = await _storage.Get("orders", "tenant-a", "api-key");
    }

    async Task Destroy()
    {
        await _client.DropDatabaseAsync(_databaseName);
        _client.Dispose();
    }

    [Fact] void should_replace_a_secret_with_the_same_scope_and_name() => _replaced.ProtectedValue.ShouldEqual("second");
    [Fact] void should_keep_one_global_secret() => _global.Count().ShouldEqual(1);
    [Fact] void should_list_the_event_store_and_its_namespaces() => _orders.Count().ShouldEqual(2);
    [Fact] void should_not_list_another_event_stores_secrets() => _other.Single().Name.ShouldEqual("other");
    [Fact] void should_remove_a_secret() => _removed.ShouldBeTrue();
    [Fact] void should_report_removing_what_is_gone() => _removedAgain.ShouldBeFalse();
    [Fact] void should_not_find_a_removed_secret() => _afterRemoval.ShouldBeNull();
}
