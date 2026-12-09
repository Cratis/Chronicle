// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.MongoDB;
using Cratis.Choreography.Storage.MongoDB.Serialization;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Diagnostics;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkFactory;

[Collection(MongoDBCollection.Name)]
public class when_a_namespace_is_removed_and_added_again(MongoDBFixture fixture) : Specification
{
    readonly string _prefix = $"sinkrebind_{Guid.NewGuid().ToString("N")[..8]}_";
    readonly ManualClock _clock = new();
    MongoClient _client;
    IMongoDBClientManager _clients;
    bool _polledRemovedNamespace;
    ServiceProvider _services;
    SinkFactory _factory;
    IEventStoreDatabase _store;
    ISinkProvenanceStorage _oldRoute;
    Exception? _oldRouteError;
    Exception? _newSinkError;
    ReadModelDefinition _readModel;

    async Task Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        _clients = Substitute.For<IMongoDBClientManager>();
        _clients.Acquire(Arg.Any<MongoClientSettings>()).Returns(_client);
        var options = Options.Create(new MongoDBOptions { Server = fixture.ConnectionString, Database = "chronicle" });
        var connections = new MongoDBStorageConnections(
            options,
            new StorageConnectionResolution(WellKnownConnectionStorage.MongoDB, new ConnectionResolutionOptions(), Substitute.For<IConnectionResolverFactory>()),
            _clients);
        var database = new Database(_clients, options, Substitute.For<ICustomSerializers>(), Options.Create(new MongoDBStorageOptions { DatabaseNamePrefix = _prefix }), connections);
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDatabase>(database)
            .AddSingleton<ISinkProvenanceCache>(_ => new SinkProvenanceCache(_clock))
            .AddSingleton<IStorageAuthorizationDiagnostics, StorageAuthorizationDiagnostics>()
            .BuildServiceProvider();
        _factory = new SinkFactory(_services, new TypeFormats());
        _store = database.GetEventStoreDatabase("store");
        var @namespace = _store.GetNamespaceDatabase("reused");
        await @namespace.GetCollection<BsonDocument>("events").InsertOneAsync(new BsonDocument("_id", 1));
        _oldRoute = _factory.GetProvenance("store", "reused", SinkName.Default);
        await _oldRoute.CompleteInventory(false);
        _readModel = new(
            "orders",
            "orders",
            "Orders",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            "orders",
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync("""{"type":"object"}""") },
            []);
    }

    async Task Because()
    {
        await _store.GetNamespaceDatabase("reused").Drop();
        _store.ForgetNamespace("reused");
        _oldRouteError = await Catch.Exception(_oldRoute.GetLease);

        // A poll around removal must not reopen the read-model database even when it no longer exists.
        await _client.DropDatabaseAsync(DatabaseNames.ForReadModels("store", "reused", _prefix));
        _clients.ClearReceivedCalls();
        _clock.Poll();
        _polledRemovedNamespace = _clients.ReceivedCalls().Any();

        _store.GetNamespaceDatabase("reused");
        var sink = _factory.CreateFor("store", "reused", _readModel);

        // Force the cached route to read durable metadata after the namespace is reopened.
        _clock.ExpireObservation();
        _newSinkError = await Catch.Exception(sink.EnsureProvenance);
    }

    [Fact] void should_retire_the_old_route() => _oldRouteError.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_not_reopen_the_removed_namespace_when_polling() => _polledRemovedNamespace.ShouldBeFalse();
    [Fact] void should_admit_a_new_sink_after_refresh() => _newSinkError.ShouldBeNull();

    async Task Destroy()
    {
        await _services.DisposeAsync();
        using var client = _client;
        using var names = await client.ListDatabaseNamesAsync();
        foreach (var name in (await names.ToListAsync()).Where(_ => _.StartsWith(_prefix, StringComparison.Ordinal)))
        {
            await client.DropDatabaseAsync(name);
        }
    }

    sealed class ManualClock : TimeProvider
    {
        readonly ITimer _timer = Substitute.For<ITimer>();
        TimerCallback? _poll;
        long _offset;

        public override long GetTimestamp() => base.GetTimestamp() + Interlocked.Read(ref _offset);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _poll = callback;
            return _timer;
        }

        internal void Poll() => _poll!(null);

        internal void ExpireObservation() => Interlocked.Add(ref _offset, 3 * TimestampFrequency);
    }
}
