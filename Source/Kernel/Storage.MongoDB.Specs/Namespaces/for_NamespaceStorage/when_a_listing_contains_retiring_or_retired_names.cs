// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces.for_NamespaceStorage;

[Collection(MongoDBCollection.Name)]
public class when_a_listing_contains_retiring_or_retired_names(MongoDBFixture fixture) : Specification
{
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    MongoClient _client;
    NamespaceStorage _names;
    IEnumerable<NamespaceState> _snapshot;

    async Task Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        var database = _client.GetDatabase(_databaseName);
        var eventStore = Substitute.For<IEventStoreDatabase>();
        eventStore.GetCollection<MongoDBNamespace>(WellKnownCollectionNames.Namespaces)
            .Returns(database.GetCollection<MongoDBNamespace>(WellKnownCollectionNames.Namespaces));
        var lifecycles = new NamespaceLifecycleStorage(database.GetCollection<BsonDocument>("lifecycles"));
        _names = new(eventStore, NullLogger<NamespaceStorage>.Instance, lifecycles);
        var now = DateTimeOffset.UtcNow;
        await _names.Create("legacy", now);
        foreach (var status in Enum.GetValues<NamespaceLifecycleStatus>())
        {
            EventStoreNamespaceName name = status.ToString();
            await _names.Create(name, now);
            var lifecycle = NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), now) with { Status = status };
            (await lifecycles.TryWrite(name, null, lifecycle)).ShouldBeTrue();
        }
    }

    async Task Because() => _snapshot = await _names.GetAll();

    Task Destroy() => _client.DropDatabaseAsync(_databaseName);

    [Fact] void should_only_list_admitted_names() => _snapshot.Select(_ => _.Name.Value).Order(StringComparer.Ordinal).ShouldEqual(["Open", "Preparing", "legacy"]);
}
