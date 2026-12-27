// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.for_CollectionNameFilter;

/// <summary>
/// MongoDB Atlas Flex and shared tiers only accept a plain string or a regular expression as the name filter of
/// listCollections, while the server these specs run against accepts any operator. This looks at the commands
/// themselves (#5431, #7364).
/// </summary>
/// <param name="fixture">The <see cref="MongoDBFixture"/>.</param>
[Collection(MongoDBCollection.Name)]
public class when_the_server_is_asked_which_collections_exist(MongoDBFixture fixture) : IAsyncLifetime
{
    const string LiveName = "sales.orders";
    const string ReplayName = "replay-sales.orders";

    static readonly ReadModelDefinition _readModel = new(
        "orders",
        LiveName,
        "Orders",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, new JsonSchema() } },
        []);

    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    readonly ConcurrentQueue<BsonDocument> _commands = new();
    IMongoClient _client = default!;
    BsonValue[] _names = [];
    string? _live;

    [Fact] public void should_filter_on_several_names_with_a_regular_expression() => _names.ShouldContain(name => name.IsBsonRegularExpression);
    [Fact] public void should_only_filter_on_a_plain_string_or_a_regular_expression() => _names.Where(name => !name.IsString && !name.IsBsonRegularExpression).ShouldBeEmpty();
    [Fact] public void should_publish_the_replay() => _live.ShouldEqual("replayed");

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        var settings = MongoClientSettings.FromConnectionString(fixture.ConnectionString);
        settings.ClusterConfigurator = builder => builder.Subscribe<CommandStartedEvent>(started =>
        {
            if (started.CommandName == "listCollections") _commands.Enqueue(started.Command.DeepClone().AsBsonDocument);
        });
        _client = new MongoClient(settings);
        var database = _client.GetDatabase(_databaseName);

        await UseAReadModelWithoutACollection(database);
        await ReplayIt(database);

        // The second time looks for the collections the first one created.
        await MaterializationBindingCollections.Ensure(database);
        await MaterializationBindingCollections.Ensure(database);

        _names = [.. _commands
            .Where(command => command.Contains("filter") && command["filter"].AsBsonDocument.Contains("name"))
            .Select(command => command["filter"]["name"])];
        var document = await database.GetCollection<BsonDocument>(LiveName).Find(FilterDefinition<BsonDocument>.Empty).SingleOrDefaultAsync();
        _live = document?["version"].AsString;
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

    static async Task UseAReadModelWithoutACollection(IMongoDatabase database) =>
        await new Sink(
            _readModel,
            Substitute.For<IMongoDBConverter>(),
            new SinkCollections(_readModel, database),
            Substitute.For<IChangesetConverter>(),
            Substitute.For<IExpandoObjectConverter>(),
            Substitute.For<IReadModelChangeStreams>()).EnsureIndexes();

    static async Task ReplayIt(IMongoDatabase database)
    {
        var collections = new SinkCollections(_readModel, database);
        var context = new ReplayContext(new ReadModelType("orders", ReadModelGeneration.First), LiveName, "sales.orders-before", DateTimeOffset.UnixEpoch);
        await collections.BeginReplay(context);
        await database.GetCollection<BsonDocument>(ReplayName).InsertOneAsync(new BsonDocument { { "_id", "order" }, { "version", "replayed" } });
        await collections.EndReplay(context);
    }
}
