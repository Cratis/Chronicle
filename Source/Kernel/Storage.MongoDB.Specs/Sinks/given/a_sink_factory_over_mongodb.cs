// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Diagnostics;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.given;

/// <summary>
/// The MongoDB <see cref="SinkFactory"/> and the sink cache over it, against a database of its own.
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
public abstract class a_sink_factory_over_mongodb(MongoDBFixture fixture) : IAsyncLifetime
{
    protected const string ContainerName = "things";
    protected const string ReplayName = "replay-things";

    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    IMongoClient _client = default!;
    ServiceProvider _services = default!;

    protected IMongoDatabase Database { get; private set; } = default!;
    protected SinkFactory Factory { get; private set; } = default!;
    protected ISinks Sinks { get; private set; } = default!;

    protected static ReplayContext Replay { get; } =
        new(new ReadModelType("replaced-sink-model", ReadModelGeneration.First), ContainerName, "things-revert", DateTimeOffset.UtcNow);

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _client = new MongoClient(fixture.ConnectionString);
        Database = _client.GetDatabase(_databaseName);

        var database = Substitute.For<IDatabase>();
        database.GetReadModelDatabase(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>()).Returns(Database);

        var storage = Substitute.For<IStorage>();
        storage.GetEventStore("store").ReadModels.GetAll().Returns(Task.FromResult<IEnumerable<ReadModelDefinition>>([]));

        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(Options.Create(new ChronicleOptions()))
            .AddSingleton(database)
            .AddSingleton(storage)
            .AddSingleton<IStorageAuthorizationDiagnostics, StorageAuthorizationDiagnostics>()
            .BuildServiceProvider();

        Factory = new SinkFactory(_services, new TypeFormats());
        Sinks = new Chronicle.Storage.Sinks.Sinks("store", "namespace", new KnownInstancesOf<ISinkFactory>([Factory]));

        // Sinks refuse every read model until the inventory of its database is complete.
        await Sinks.GetProvenance(Definition("{}")).CompleteInventory(false);

        await Establish();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await _client.DropDatabaseAsync(_databaseName);
        }
        finally
        {
            await _services.DisposeAsync();
            _client.Dispose();
        }
    }

    /// <summary>
    /// Brings the sinks to the state the specification is about.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected abstract Task Establish();

    protected static ReadModelDefinition Definition(string schema) =>
        new(
            "replaced-sink-model",
            ContainerName,
            "Thing",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromJson(schema) },
            []);

    protected static Key KeyFor(string key) => new(key, ArrayIndexers.NoIndexers);

    protected static Task<IEnumerable<FailedPartition>> Set(ISink sink, string key, string property, object value) =>
        sink.ApplyChanges(
            KeyFor(key),
            Changeset(new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference(new PropertyPath(property), null, value)])),
            1UL);

    protected static IChangeset<AppendedEvent, ExpandoObject> Changeset(Change change)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns([change]);
        return changeset;
    }

    protected async Task<BsonDocument?> DocumentIn(string collectionName, string key) =>
        await Database.GetCollection<BsonDocument>(collectionName).Find(Builders<BsonDocument>.Filter.Eq("_id", key)).FirstOrDefaultAsync();
}
