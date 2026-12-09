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
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkFactory;

[Collection(MongoDBCollection.Name)]
public class when_a_namespace_is_removed_and_added_again(MongoDBFixture fixture) : Specification
{
    readonly string _prefix = $"sinkrebind_{Guid.NewGuid().ToString("N")[..8]}_";
    readonly ManualClock _clock = new();
    MongoClient _client;
    int _provenanceReads;
    int _removedRouteReads;
    ServiceProvider _services;
    SinkFactory _factory;
    IEventStoreDatabase _store;
    ISinkProvenanceStorage _oldRoute;
    SinkProvenanceLease _oldLease;
    Exception? _oldRouteError;
    Exception? _newSinkError;
    ReadModelDefinition _readModel;

    async Task Establish()
    {
        var readModels = DatabaseNames.ForReadModels("store", "reused", _prefix);
        var settings = MongoClientSettings.FromConnectionString(fixture.ConnectionString);
        settings.ClusterConfigurator = cluster => cluster.Subscribe<CommandStartedEvent>(command =>
        {
            if (command.DatabaseNamespace.DatabaseName == readModels &&
                command.CommandName == "find" && command.Command["find"] == SinkProvenanceNames.Metadata)
            {
                Interlocked.Increment(ref _provenanceReads);
            }
        });
        _client = new MongoClient(settings);
        var clients = Substitute.For<IMongoDBClientManager>();
        clients.Acquire(Arg.Any<MongoClientSettings>()).Returns(_client);
        var options = Options.Create(new MongoDBOptions { Server = fixture.ConnectionString, Database = "chronicle" });
        var connections = new MongoDBStorageConnections(
            options,
            new StorageConnectionResolution(WellKnownConnectionStorage.MongoDB, new ConnectionResolutionOptions(), Substitute.For<IConnectionResolverFactory>()),
            clients);
        var database = new Database(clients, options, Substitute.For<ICustomSerializers>(), Options.Create(new MongoDBStorageOptions { DatabaseNamePrefix = _prefix }), connections);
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
        _oldLease = await _oldRoute.GetLease();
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

        var readsBeforePoll = Volatile.Read(ref _provenanceReads);
        _clock.ExpireObservation();
        _clock.Poll();

        // Join any refresh started by the poll before checking which commands reached MongoDB.
        await Catch.Exception(_oldLease.Ensure);
        _removedRouteReads = Volatile.Read(ref _provenanceReads) - readsBeforePoll;

        _store.GetNamespaceDatabase("reused");
        var sink = _factory.CreateFor("store", "reused", _readModel);

        // Force the cached route to read durable metadata after the namespace is reopened.
        _clock.ExpireObservation();
        _newSinkError = await Catch.Exception(sink.EnsureProvenance);
    }

    [Fact] void should_retire_the_old_route() => _oldRouteError.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_not_reopen_the_removed_namespace_when_polling() => _removedRouteReads.ShouldEqual(0);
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
