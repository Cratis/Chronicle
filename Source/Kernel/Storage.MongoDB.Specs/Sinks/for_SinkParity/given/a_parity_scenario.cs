// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reducers;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkParity.given;

/// <summary>
/// Base for cross-sink parity scenarios. The same sequence of projected read-model states is
/// driven through both the in-memory sink and a real MongoDB sink, and the resulting documents
/// are compared so that any divergence in how the two sinks apply a changeset fails the spec.
/// </summary>
/// <param name="fixture">The shared <see cref="MongoDBFixture"/> providing a MongoDB container.</param>
public abstract class a_parity_scenario(MongoDBFixture fixture) : Specification
{
    readonly ObjectComparer _objectComparer = new();

    int _appliedStates;
    IMongoClient _client = default!;
    string _databaseName = default!;
    string _containerName = default!;
    InMemorySink _inMemorySink = default!;
    Sink _mongoSink = default!;
    ReducerPipeline _inMemoryPipeline = default!;
    ReducerPipeline _mongoPipeline = default!;
    IReadModelsCompliance _compliance = default!;
    JsonSchema _schema = default!;
    Key _key = default!;

    /// <summary>Gets the read-model type whose schema drives the sinks (when <see cref="CreateSchema"/> is not overridden).</summary>
    protected virtual Type ReadModelType => typeof(object);

    /// <summary>Gets the key value the read model is stored under.</summary>
    protected virtual object KeyValue => "root-1";

    /// <summary>Gets the ordered projected states applied (each factory produces a fresh instance per sink).</summary>
    protected abstract IReadOnlyList<Func<ExpandoObject>> States { get; }

    /// <summary>Creates the read-model schema. Override to build from JSON (e.g. to carry compliance metadata).</summary>
    /// <returns>The read-model <see cref="JsonSchema"/>.</returns>
    protected virtual JsonSchema CreateSchema() => JsonSchema.FromType(ReadModelType);

    /// <summary>Creates the compliance used by both pipelines. Override to drive real encrypt-at-rest.</summary>
    /// <returns>The <see cref="IReadModelsCompliance"/> shared by both sinks.</returns>
    protected virtual IReadModelsCompliance CreateCompliance() => new PassthroughReadModelsCompliance();

    /// <summary>Gets a value indicating whether stored state is released (decrypted) before the cross-sink comparison.</summary>
    protected virtual bool ReleaseBeforeComparing => false;

    /// <summary>Gets whether legacy scenarios apply their states during setup.</summary>
    protected virtual bool ApplyStatesDuringEstablish => true;

    /// <summary>Folds the next state with the released current state supplied by the pipeline.</summary>
    /// <param name="current">The released current state, or null on the first reduction.</param>
    /// <param name="next">The next state represented by the event.</param>
    /// <returns>The complete reduced state.</returns>
    protected virtual ExpandoObject Reduce(ExpandoObject? current, ExpandoObject next) => next;

    public ExpandoObject? InMemoryResult { get; private set; }

    public ExpandoObject? MongoResult { get; private set; }

    public IReadOnlyList<PropertyDifference> ParityDifferences { get; private set; } = [];

    /// <summary>
    /// Gets the document the MongoDB sink actually stored, as raw BSON.
    /// </summary>
    /// <remarks>
    /// Reading it back through the sink answers with whatever the schema round-trip makes of the bytes, which is
    /// precisely what hides a question about the bytes themselves - an absent field and a stored zero come back
    /// alike. Anything asking what the sink wrote has to look at what is on disk.
    /// </remarks>
    public BsonDocument? StoredDocument { get; private set; }

    /// <summary>Gets a human-readable description of any divergence, or empty when the sinks match.</summary>
    public string ParityReport { get; private set; } = string.Empty;

    async Task Establish()
    {
        _databaseName = MongoDBSpecDatabaseNames.New();
        _client = new MongoClient(fixture.ConnectionString);
        var database = _client.GetDatabase(_databaseName);
        _schema = CreateSchema();
        _key = new Key(KeyValue, ArrayIndexers.NoIndexers);

        var typeFormats = new TypeFormats();
        _containerName = $"parity_{Guid.NewGuid():N}";
        var readModel = CreateReadModelDefinition();
        var expandoObjectConverter = new ExpandoObjectConverter(typeFormats);

        _inMemorySink = new InMemorySink(readModel, typeFormats);

        var collections = new SinkCollections(readModel, database);
        var mongoDBConverter = new MongoDBConverter(expandoObjectConverter, typeFormats, readModel, NullLogger<MongoDBConverter>.Instance);
        var changesetConverter = new ChangesetConverter(readModel, mongoDBConverter, collections, expandoObjectConverter);
        _mongoSink = new Sink(readModel, mongoDBConverter, collections, changesetConverter, expandoObjectConverter, Substitute.For<IReadModelChangeStreams>());

        _compliance = CreateCompliance();
        _inMemoryPipeline = new ReducerPipeline(readModel, _inMemorySink, _objectComparer, _compliance, "test-store", "test-namespace", () => Task.CompletedTask);
        _mongoPipeline = new ReducerPipeline(readModel, _mongoSink, _objectComparer, _compliance, "test-store", "test-namespace", () => Task.CompletedTask);

        if (ApplyStatesDuringEstablish)
        {
            await ApplyStates();
        }
    }

    /// <summary>Applies the scenario's states through both pipelines and reads their persisted results.</summary>
    /// <returns>The asynchronous operation.</returns>
    protected async Task ApplyStates()
    {
        foreach (var state in States)
        {
            await ApplyThroughBoth(state);
        }

        InMemoryResult = await _inMemorySink.FindOrDefault(_key);
        MongoResult = await _mongoSink.FindOrDefault(_key);
        StoredDocument = await _client.GetDatabase(_databaseName).GetCollection<BsonDocument>(_containerName)
            .Find(Builders<BsonDocument>.Filter.Empty)
            .FirstOrDefaultAsync();

        if (InMemoryResult is not null && MongoResult is not null)
        {
            // With real encryption the two sinks store non-deterministic ciphertext, so a meaningful
            // cross-sink comparison is of the released (decrypted) read models, not the bytes at rest.
            var inMemory = ReleaseBeforeComparing ? await _compliance.Release("test-store", "test-namespace", _schema, InMemoryResult) : InMemoryResult;
            var mongo = ReleaseBeforeComparing ? await _compliance.Release("test-store", "test-namespace", _schema, MongoResult) : MongoResult;

            // Compare the read-model data only. Sink-internal metadata (the '__'-prefixed
            // last-handled-sequence-number and friends) is not part of the projected read model
            // and is legitimately tracked differently by each sink.
            _objectComparer.Compare(WithoutMetadata(inMemory), WithoutMetadata(mongo), out var differences);
            ParityDifferences = differences.ToArray();
            ParityReport = string.Join(
                " || ",
                ParityDifferences.Select(_ => $"{_.PropertyPath.Path}: in-memory='{_.Original}' mongo='{_.Changed}'"));
        }
    }

    static ExpandoObject WithoutMetadata(ExpandoObject instance)
    {
        var clone = new ExpandoObject();
        var target = (IDictionary<string, object?>)clone;
        foreach (var (key, value) in (IDictionary<string, object?>)instance)
        {
            if (!key.StartsWith("__", StringComparison.Ordinal))
            {
                target[key] = value;
            }
        }

        return clone;
    }

    async Task Destroy()
    {
        _inMemorySink?.Dispose();
        if (_databaseName is not null)
        {
            await _client.DropDatabaseAsync(_databaseName);
        }
    }

    protected static ExpandoObject Expando(params (string Key, object? Value)[] properties)
    {
        var instance = new ExpandoObject();
        var dictionary = (IDictionary<string, object?>)instance;
        foreach (var (key, value) in properties)
        {
            dictionary[key] = value;
        }

        return instance;
    }

    async Task ApplyThroughBoth(Func<ExpandoObject> stateFactory)
    {
        // Each state stands for a distinct event, so it has to carry its own sequence number: the reducer
        // pipeline only writes a state that advances the read model's watermark, and reusing one number would
        // make every state after the first a no-op.
        var sequenceNumber = new EventSequenceNumber((ulong)_appliedStates++);

        await _inMemoryPipeline.Reduce(
            new ReducerContext([CreateEvent(sequenceNumber)], _key),
            (_, current) => Task.FromResult(new ReducerSubscriberResult(ObserverSubscriberResult.Ok(sequenceNumber), Reduce(current, stateFactory()))));

        await _mongoPipeline.Reduce(
            new ReducerContext([CreateEvent(sequenceNumber)], _key),
            (_, current) => Task.FromResult(new ReducerSubscriberResult(ObserverSubscriberResult.Ok(sequenceNumber), Reduce(current, stateFactory()))));
    }

    ReadModelDefinition CreateReadModelDefinition() =>
        new(
            "test-parity-read-model",
            _containerName,
            "TestParityReadModel",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                { ReadModelGeneration.First, _schema }
            },
            []);

    AppendedEvent CreateEvent(EventSequenceNumber sequenceNumber)
    {
        var context = EventContext.From(
            "test-store",
            "test-namespace",
            EventType.Unknown,
            EventSourceType.Default,
            _key.Value.ToString()!,
            EventStreamType.All,
            EventStreamId.Default,
            sequenceNumber,
            CorrelationId.NotSet);

        return new AppendedEvent(context, new ExpandoObject());
    }

    sealed class PassthroughReadModelsCompliance : IReadModelsCompliance
    {
        public Task<ExpandoObject> WithholdErased(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, ExpandoObject instance) =>
            Task.FromResult(instance);

        public Task<ExpandoObject> Apply(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, string identifier, ExpandoObject instance) =>
            Task.FromResult(instance);

        public Task<JsonObject> ReleaseJson(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, JsonObject instance) =>
            Task.FromResult(instance);

        public Task<JsonObject> ReleaseJson(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, JsonObject instance, string? subject, IReadOnlyDictionary<string, string> subjects) =>
            Task.FromResult(instance);

        public Task<ExpandoObject> Release(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, ExpandoObject instance) =>
            Task.FromResult(instance);

        public Task<ExpandoObject> ReleaseForUpdate(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, ExpandoObject instance) =>
            Task.FromResult(instance);

        public Task<IEnumerable<ExpandoObject>> Release(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, JsonSchema schema, IEnumerable<ExpandoObject> instances) =>
            Task.FromResult(instances);
    }
}
