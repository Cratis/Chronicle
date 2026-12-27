// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.ReadModels;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_a_publish_was_cut_short.given;

/// <summary>
/// A rebuilt read model is published with three renames: the replay collection is claimed, the live collection is
/// moved aside, and the claimed collection becomes the live one. A server can stop between any two of them (#7293).
/// </summary>
/// <param name="connectionString">The connection string of the MongoDB server.</param>
public abstract class a_publish_cut_short(string connectionString) : IAsyncLifetime
{
    protected const string LiveName = "things";
    protected const string ReplayName = "replay-things";
    protected const string PromotingName = "replay-things-promoting";
    protected const string RevertName = "things-20261227060000-0a1b2c3d";

    static readonly ReadModelDefinition _readModel = new(
        "thing",
        LiveName,
        "Thing",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, new JsonSchema() } },
        []);

    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    IMongoClient _client = default!;
    IMongoClient _serverClient = default!;
    IMongoDatabase _serverDatabase = default!;

    /// <summary>
    /// Initializes a new instance of the <see cref="a_publish_cut_short"/> class on a standalone server.
    /// </summary>
    /// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
    protected a_publish_cut_short(MongoDBFixture fixture)
        : this(fixture.ConnectionString)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="a_publish_cut_short"/> class on a replica set, for what needs transactions.
    /// </summary>
    /// <param name="fixture">The <see cref="ReplicaSetMongoDBFixture"/>.</param>
    protected a_publish_cut_short(ReplicaSetMongoDBFixture fixture)
        : this(fixture.ConnectionString)
    {
    }

    protected static ReplayContext Context { get; } =
        new(new ReadModelType("thing", ReadModelGeneration.First), LiveName, RevertName, DateTimeOffset.UnixEpoch);

    /// <summary>
    /// Gets the database as the specification itself uses it, without going through a server.
    /// </summary>
    protected IMongoDatabase Database { get; private set; } = default!;

    /// <summary>
    /// Gets the logger every server logs to.
    /// </summary>
    protected ILogger<SinkCollections> Logger { get; } = Substitute.For<ILogger<SinkCollections>>();

    /// <summary>
    /// Gets or sets what happens right before a server sends a command.
    /// </summary>
    protected Action<BsonDocument> BeforeCommand { get; set; } = _ => { };

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        Logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        _client = new MongoClient(connectionString);
        Database = _client.GetDatabase(_databaseName);

        var settings = MongoClientSettings.FromConnectionString(connectionString);
        settings.ClusterConfigurator = builder => builder.Subscribe<CommandStartedEvent>(started => BeforeCommand(started.Command));
        _serverClient = new MongoClient(settings);
        _serverDatabase = _serverClient.GetDatabase(_databaseName);

        await Establish();
        await Because();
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
            _serverClient.Dispose();
            _client.Dispose();
        }
    }

    /// <summary>
    /// Brings the database to the state the specification starts from.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected abstract Task Establish();

    /// <summary>
    /// Performs what is specified.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected abstract Task Because();

    protected SinkCollections CollectionsOfAServer(IRegisteredReadModels? registered = null, TimeOfDayFormat requested = TimeOfDayFormat.Date) =>
        new(_readModel, _serverDatabase, Logger, registeredReadModels: registered) { RequestedFormat = requested };

    protected Sink SinkOfAServer(IRegisteredReadModels? registered = null) =>
        new(
            _readModel,
            Substitute.For<IMongoDBConverter>(),
            CollectionsOfAServer(registered),
            Substitute.For<IChangesetConverter>(),
            Substitute.For<IExpandoObjectConverter>(),
            Substitute.For<IReadModelChangeStreams>());

    protected Task Write(string collection, string version, string id = "thing") =>
        Database.GetCollection<BsonDocument>(collection).InsertOneAsync(new BsonDocument { { "_id", id }, { "version", version } });

    /// <summary>
    /// The server stopped after it had claimed the rebuilt collection.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task StopAfterClaiming()
    {
        await Write(LiveName, "before");
        await Write(ReplayName, "replayed");
        await Database.RenameCollectionAsync(ReplayName, PromotingName);
    }

    /// <summary>
    /// The server stopped after it had moved the live collection aside.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task StopAfterMovingLiveAside()
    {
        await StopAfterClaiming();
        await Database.RenameCollectionAsync(LiveName, RevertName);
    }

    /// <summary>
    /// Lets another server publish the claimed collection right before this one's rename to live is sent.
    /// </summary>
    protected void LetAnotherServerPublishFirst() =>
        BeforeCommand = command =>
        {
            if (!IsRenameTo(command, LiveName)) return;
            BeforeCommand = _ => { };
            Database.RenameCollection(PromotingName, LiveName);
        };

    protected bool IsRenameTo(BsonDocument command, string target) =>
        command.Contains("renameCollection") && command["to"].AsString == $"{_databaseName}.{target}";

    protected int LoggedLines() => Logger.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILogger.Log));

    protected async Task<IReadOnlyList<string>> CollectionNames() =>
        await (await Database.ListCollectionNamesAsync()).ToListAsync();

    protected async Task<string?> VersionIn(string collection, string id = "thing")
    {
        var document = await Database.GetCollection<BsonDocument>(collection).Find(new BsonDocument("_id", id)).FirstOrDefaultAsync();
        return document?["version"].AsString;
    }
}
