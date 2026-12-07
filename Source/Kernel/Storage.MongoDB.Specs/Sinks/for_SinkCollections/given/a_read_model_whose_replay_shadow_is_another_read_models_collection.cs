// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.given;

public abstract class a_read_model_whose_replay_shadow_is_another_read_models_collection(MongoDBFixture fixture, bool emptyVictim = false) : IAsyncLifetime
{
    protected const string Primary = "orders";
    protected const string Victim = "replay-orders";
    protected const string Promoting = "replay-orders-promoting";
    protected const string Revert = "orders-revert";

    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    IMongoClient _client = default!;
    IMongoDatabase _database = default!;

    protected SinkCollections Collections { get; private set; } = default!;
    protected ReplayContext Context { get; } = new(new ReadModelType("orders", ReadModelGeneration.First), Primary, Revert, DateTimeOffset.UnixEpoch);

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _client = new MongoClient(fixture.ConnectionString);
        _database = _client.GetDatabase(_databaseName);
        var orders = new ReadModelDefinition(
            "orders",
            Primary,
            "Orders",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>(),
            []);
        var victim = orders with { Identifier = "victim", ContainerName = Victim };
        var registered = Substitute.For<IRegisteredReadModels>();
        registered.GetAll().Returns([orders, victim]);
        Collections = new SinkCollections(orders, _database, registeredReadModels: registered);
        await GetCollection(Primary).InsertOneAsync(Document("before"));
        if (emptyVictim) await _database.CreateCollectionAsync(Victim);
        else await GetCollection(Victim).InsertOneAsync(Document("victim"));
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
            _client.Dispose();
        }
    }

    protected static BsonDocument Document(string version) => new() { { "_id", "order" }, { "version", version } };

    protected async Task<IReadOnlyList<string>> CollectionNames() => await (await _database.ListCollectionNamesAsync()).ToListAsync();

    protected async Task<string?> VersionIn(string name)
    {
        var document = await GetCollection(name).Find(FilterDefinition<BsonDocument>.Empty).SingleOrDefaultAsync();
        return document?["version"].AsString;
    }

    IMongoCollection<BsonDocument> GetCollection(string name) => _database.GetCollection<BsonDocument>(name);
}
