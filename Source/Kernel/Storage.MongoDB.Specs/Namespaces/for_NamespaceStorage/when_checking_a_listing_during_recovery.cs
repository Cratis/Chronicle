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
public class when_checking_a_listing_during_recovery(MongoDBFixture fixture) : Specification
{
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    MongoClient _client;
    NamespaceStorage _names;
    bool _listedBeforeDeletion;
    bool _listedUnderDifferentCase;
    bool _listedAfterDeletion;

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
        await _names.Create("Tenant", now);
        var lifecycle = NamespaceLifecycle.Open("Tenant", NamespaceIncarnationId.New(), now) with { Status = NamespaceLifecycleStatus.RecoveryRequired };
        (await lifecycles.TryWrite("Tenant", null, lifecycle)).ShouldBeTrue();
    }

    async Task Because()
    {
        _listedBeforeDeletion = await _names.IsListed("Tenant");
        _listedUnderDifferentCase = await _names.IsListed("tenant");
        await _names.Delete("Tenant");
        _listedAfterDeletion = await _names.IsListed("Tenant");
    }

    Task Destroy() => _client.DropDatabaseAsync(_databaseName);

    [Fact] void should_find_the_listing_while_admission_is_closed() => _listedBeforeDeletion.ShouldBeTrue();
    [Fact] void should_not_match_a_differently_cased_name() => _listedUnderDifferentCase.ShouldBeFalse();
    [Fact] void should_not_find_the_listing_after_deletion() => _listedAfterDeletion.ShouldBeFalse();
}
