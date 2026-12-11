// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Arc;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces.for_NamespaceStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_listed_namespace_begins_closing(ReplicaSetMongoDBFixture fixture) : Specification
{
    const string Name = "closing-namespace";
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    ArcApplication _application;
    MongoClient _client;
    NamespaceStorage _names;
    NamespaceLifecycleStorage _lifecycles;
    NamespaceLifecycle _open;
    IEnumerable<NamespaceState> _observed;
    bool _stillListed;

    async Task Establish()
    {
        var builder = ArcApplication.CreateBuilder();
        builder.Services.AddCratisArcCore();
        builder.Services.AddCratisMongoDB(configureMongoDB: SpecSerializationSetup.ConfigureLikeTheServer);
        _application = builder.Build();

        _client = new MongoClient(fixture.ConnectionString);
        var database = _client.GetDatabase(_databaseName);
        var eventStore = Substitute.For<IEventStoreDatabase>();
        eventStore.GetCollection<MongoDBNamespace>(WellKnownCollectionNames.Namespaces)
            .Returns(database.GetCollection<MongoDBNamespace>(WellKnownCollectionNames.Namespaces));
        var lifecycleCollection = database.GetCollection<BsonDocument>(WellKnownCollectionNames.NamespaceLifecycles);
        _lifecycles = new(lifecycleCollection);
        _names = new(eventStore, NullLogger<NamespaceStorage>.Instance, _lifecycles);
        var now = DateTimeOffset.UtcNow;
        await _names.Create(Name, now);
        _open = NamespaceLifecycle.Open(Name, NamespaceIncarnationId.New(), now);
        (await _lifecycles.TryWrite(Name, null, _open)).ShouldBeTrue();
    }

    async Task Because()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var snapshots = _names.ObserveAll().Publish();
        var initial = snapshots.FirstAsync().ToTask(deadline.Token);
        var updated = snapshots.Skip(1).FirstAsync().ToTask(deadline.Token);
        using var subscription = snapshots.Connect();
        (await initial).Select(_ => _.Name.Value).ShouldEqual([Name]);

        var closing = _open.BeginRemoval(Guid.NewGuid(), DateTimeOffset.UtcNow);
        (await _lifecycles.TryWrite(Name, _open.Revision, closing)).ShouldBeTrue();
        _observed = await updated;
        _stillListed = await _names.IsListed(Name);
    }

    async Task Destroy()
    {
        await _application.DisposeAsync();
        await _client.DropDatabaseAsync(_databaseName);
        _client.Dispose();
    }

    [Fact]
    void should_stop_publishing_the_namespace_before_its_listing_is_deleted()
    {
        _observed.ShouldBeEmpty();
        _stillListed.ShouldBeTrue();
    }
}
