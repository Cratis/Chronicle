// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Arc;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces.for_NamespaceStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_observing_listed_namespaces_without_lifecycle_records(ReplicaSetMongoDBFixture fixture) : Specification
{
    const string InitialName = "legacy-namespace";
    const string AddedName = "another-namespace";
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    ArcApplication _application;
    MongoClient _client;
    NamespaceStorage _names;
    string[] _initial;
    string[] _updated;

    async Task Establish()
    {
        var builder = ArcApplication.CreateBuilder();
        builder.Services.AddCratisArcCore();
        builder.Services.AddCratisMongoDB(configureMongoDB: SpecSerializationSetup.ConfigureLikeTheServer);
        _application = builder.Build();

        _client = new MongoClient(fixture.ConnectionString);
        var database = _client.GetDatabase(_databaseName);
        await database.CreateCollectionAsync(WellKnownCollectionNames.NamespaceLifecycles);
        var eventStore = Substitute.For<IEventStoreDatabase>();
        eventStore.GetCollection<MongoDBNamespace>(WellKnownCollectionNames.Namespaces)
            .Returns(database.GetCollection<MongoDBNamespace>(WellKnownCollectionNames.Namespaces));
        var lifecycles = new NamespaceLifecycleStorage(database.GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceLifecycles));
        _names = new(eventStore, NullLogger<NamespaceStorage>.Instance, lifecycles);
        await _names.Create(InitialName, DateTimeOffset.UtcNow);
    }

    async Task Because()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var snapshots = _names.ObserveAll()
            .Select(namespaces => namespaces.Select(_ => _.Name.Value).Order(StringComparer.Ordinal).ToArray())
            .Publish();
        var initial = snapshots.FirstAsync().ToTask(deadline.Token);
        var updated = snapshots.Skip(1).FirstAsync().ToTask(deadline.Token);
        using var subscription = snapshots.Connect();
        _initial = await initial;
        await _names.Create(AddedName, DateTimeOffset.UtcNow);
        _updated = await updated;
    }

    async Task Destroy()
    {
        await _application.DisposeAsync();
        await _client.DropDatabaseAsync(_databaseName);
        _client.Dispose();
    }

    [Fact]
    void should_publish_the_initial_listing_and_later_additions()
    {
        _initial.ShouldEqual([InitialName]);
        _updated.ShouldEqual([AddedName, InitialName]);
    }
}
