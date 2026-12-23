// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites.given;

/// <summary>
/// One counter document that events of several partitions increment, in a real MongoDB replica set.
/// </summary>
/// <param name="fixture">The shared <see cref="ReplicaSetMongoDBFixture"/> providing a replica set.</param>
public abstract class a_counter_written_by_several_partitions(ReplicaSetMongoDBFixture fixture) : Specification
{
    protected const string CounterId = "counter";

    IMongoClient _client = default!;
    IMongoClient _otherClient = default!;
    string _databaseName = default!;
    Func<CommandStartedEvent, bool>? _interruptWhen;
    Action? _interrupt;

    protected Sink _sink = default!;
    protected IMongoDatabase _database = default!;
    protected IMongoCollection<BsonDocument> _collection = default!;
    protected IMongoDatabase _otherDatabase = default!;
    protected ReadModelDefinition _readModel = default!;

    void Establish()
    {
        _databaseName = MongoDBSpecDatabaseNames.New();
        var settings = MongoClientSettings.FromConnectionString(fixture.ConnectionString);
        settings.ClusterConfigurator = cluster => cluster.Subscribe<CommandStartedEvent>(OnCommandStarted);
        _client = new MongoClient(settings);
        _otherClient = new MongoClient(fixture.ConnectionString);
        _database = _client.GetDatabase(_databaseName);
        _otherDatabase = _otherClient.GetDatabase(_databaseName);
        _readModel = CreateReadModelDefinition();
        _sink = CreateSink(_readModel, _database);
        _collection = _database.GetCollection<BsonDocument>(_readModel.ContainerName);
    }

    async Task Destroy()
    {
        if (_databaseName is not null)
        {
            await _client.DropDatabaseAsync(_databaseName);
            _client.Dispose();
            _otherClient.Dispose();
        }
    }

    /// <summary>
    /// Runs something once, from another client's point of view, just before the sink sends the first command matching.
    /// </summary>
    /// <param name="when">Matches the command to run it before.</param>
    /// <param name="what">What to run.</param>
    protected void Interrupt(Func<CommandStartedEvent, bool> when, Action what)
    {
        _interrupt = what;
        _interruptWhen = when;
    }

    void OnCommandStarted(CommandStartedEvent command)
    {
        if (_interruptWhen?.Invoke(command) != true)
        {
            return;
        }

        _interruptWhen = null;
        _interrupt!();
    }

    /// <summary>
    /// Whether a command is the lookup every attempt to write starts with: by the exact name, which MongoDB answers without
    /// going through the other collections. The lookup that follows when the collection is missing does not count.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns>True if it is.</returns>
    protected bool LooksUpDestination(CommandStartedEvent command) =>
        command.CommandName == "listCollections" && command.Command["filter"]["name"] == Container;

    protected static Key KeyOf(string id) => new(id, ArrayIndexers.NoIndexers);

    /// <summary>
    /// Reads the counter, adds one to it and writes it back exactly once, the way a pipeline attempt does.
    /// </summary>
    /// <param name="partition">The event source id of the event.</param>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task Increment(string partition, ulong sequenceNumber)
    {
        var key = KeyOf(CounterId);
        var initial = await _sink.FindOrDefault(key) ?? new ExpandoObject();
        await _sink.ApplyChanges(key, CountSetTo(initial, partition, sequenceNumber), sequenceNumber, SinkWriteMode.ExactlyOnce);
    }

    /// <summary>
    /// Writes a document exactly once without reading it first, so that the write is the only thing that looks at the collections.
    /// </summary>
    /// <param name="documentId">The id of the document, which is also the partition of the event.</param>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    /// <returns>Awaitable task.</returns>
    protected Task Apply(string documentId, ulong sequenceNumber) =>
        _sink.ApplyChanges(KeyOf(documentId), CountSetTo(new ExpandoObject(), documentId, sequenceNumber), sequenceNumber, SinkWriteMode.ExactlyOnce);

    protected string Container => _readModel.ContainerName.Value;

    protected IMongoCollection<BsonDocument> Ledger => _otherDatabase.GetCollection<BsonDocument>(SinkProvenanceNames.AppliedLedger);

    protected async Task<BsonValue?> UuidOf(string name)
    {
        var options = new ListCollectionsOptions { Filter = new BsonDocument("name", name) };
        var listed = await (await _otherDatabase.ListCollectionsAsync(options)).ToListAsync();
        return listed.Count == 0 ? null : listed[0]["info"]["uuid"];
    }

    protected async Task<BsonValue> CollectionOfPosition(ulong sequenceNumber) =>
        (await Ledger.Find(Builders<BsonDocument>.Filter.Eq("s", (long)sequenceNumber)).SingleAsync())["c"];

    protected async Task<int?> CountIn(string collectionName)
    {
        var document = await _otherDatabase.GetCollection<BsonDocument>(collectionName).Find(Builders<BsonDocument>.Filter.Eq("_id", CounterId)).FirstOrDefaultAsync();
        return document?["count"].ToInt32();
    }

    protected ReplayContext ContextRevertingTo(string revertName) =>
        new(new ReadModelType(_readModel.Identifier, ReadModelGeneration.First), Container, revertName, DateTimeOffset.UtcNow);

    protected static bool IsCommand(CommandStartedEvent command, string name, string target) =>
        command.CommandName == name && command.Command[name].AsString == target;

    protected async Task<int> StoredCount() =>
        (await _collection.Find(Builders<BsonDocument>.Filter.Eq("_id", CounterId)).SingleAsync())["count"].ToInt32();

    protected async Task<long> LedgerRows() =>
        await _database.GetCollection<BsonDocument>(SinkProvenanceNames.AppliedLedger).CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);

    static IChangeset<AppendedEvent, ExpandoObject> CountSetTo(ExpandoObject initial, string partition, ulong sequenceNumber)
    {
        var values = (IDictionary<string, object?>)initial;
        var previous = values.TryGetValue("count", out var existing) && existing is not null
            ? Convert.ToInt32(existing, CultureInfo.InvariantCulture)
            : 0;
        var count = previous + 1;

        var state = new ExpandoObject();
        foreach (var (name, value) in values)
        {
            ((IDictionary<string, object?>)state)[name] = value;
        }

        ((IDictionary<string, object?>)state)["count"] = count;

        PropertyDifference[] differences = [new PropertyDifference(new PropertyPath("count"), previous, count)];
        var propertiesChanged = new PropertiesChanged<ExpandoObject>(state, differences);

        var incoming = new AppendedEvent(EventContext.Empty with { EventSourceId = partition, SequenceNumber = sequenceNumber }, new ExpandoObject());
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.Incoming.Returns(incoming);
        changeset.InitialState.Returns(initial);
        changeset.CurrentState.Returns(state);
        Change[] changes = [propertiesChanged];
        changeset.Changes.Returns(changes);
        changeset.HasBeenRemoved().Returns(false);
        changeset.HasJoined().Returns(false);
        return changeset;
    }

    static Sink CreateSink(ReadModelDefinition readModel, IMongoDatabase database)
    {
        var typeFormats = new TypeFormats();
        var expandoObjectConverter = new ExpandoObjectConverter(typeFormats);
        var collections = new SinkCollections(readModel, database);
        var mongoDBConverter = new MongoDBConverter(expandoObjectConverter, typeFormats, readModel, NullLogger<MongoDBConverter>.Instance);
        var changesetConverter = new ChangesetConverter(readModel, mongoDBConverter, collections, expandoObjectConverter);
        return new Sink(readModel, mongoDBConverter, collections, changesetConverter, expandoObjectConverter, Substitute.For<IReadModelChangeStreams>());
    }

    static ReadModelDefinition CreateReadModelDefinition() =>
        new(
            "test-exactly-once-counter-read-model",
            "TestExactlyOnceCounterReadModel",
            $"exactly_once_counters_{Guid.NewGuid():N}",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                { ReadModelGeneration.First, JsonSchema.FromType<Counter>() }
            },
            []);

    record Counter(string Id, int Count);
}
