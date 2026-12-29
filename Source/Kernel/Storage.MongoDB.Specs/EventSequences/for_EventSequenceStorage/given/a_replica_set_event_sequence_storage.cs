// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.given;

public abstract class a_replica_set_event_sequence_storage(ReplicaSetMongoDBFixture fixture) : Specification
{
    protected EventSequenceStorage _storage;
    protected ScheduledAppends.ScheduledAppendsStorage _schedules;
    protected IMongoCollection<Event> _collection;
    protected Json.IExpandoObjectConverter _expandoObjectConverter;
    protected IEventTypesStorage _eventTypesStorage;
    protected IIdentityStorage _identityStorage;
    protected EventType _eventType;
    protected IMongoCollection<BsonDocument> _rawEvents;

    IMongoClient _client;
    string _databaseName;

    protected virtual Func<long> BatchRetryTimestamp => Stopwatch.GetTimestamp;

    void Establish()
    {
        _eventType = new EventType("some-event", EventTypeGeneration.First);
        _databaseName = MongoDBSpecDatabaseNames.New();
        var settings = MongoClientSettings.FromConnectionString(fixture.ConnectionString);
        ConfigureClient(settings);
        _client = new MongoClient(settings);
        var database = _client.GetDatabase(_databaseName);
        var collection = database.GetCollection<Event>("event-log");
        _collection = collection;

        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        namespaceDatabase.Client.Returns(_client);
        namespaceDatabase.GetEventSequenceCollectionFor(Arg.Any<EventSequenceId>()).Returns(collection);
        _rawEvents = database.GetCollection<BsonDocument>("event-log");
        namespaceDatabase.GetEventSequenceCollectionAsBsonFor(Arg.Any<EventSequenceId>()).Returns(_rawEvents);

        _eventTypesStorage = Substitute.For<IEventTypesStorage>();
        _eventTypesStorage.GetFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>())
            .Returns(new EventTypeSchema(_eventType, EventTypeOwner.None, EventTypeSource.Unknown, new JsonSchema()));

        var identityStorage = _identityStorage = Substitute.For<IIdentityStorage>();
        identityStorage.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);

        _expandoObjectConverter = Substitute.For<Json.IExpandoObjectConverter>();
        _expandoObjectConverter.ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<JsonSchema>()).Returns(new JsonObject());

        _schedules = new ScheduledAppends.ScheduledAppendsStorage(database);
        _storage = new EventSequenceStorage(
            "test-store",
            "test-namespace",
            EventSequenceId.Log,
            namespaceDatabase,
            new EventConverter("test-store", "test-namespace", _eventTypesStorage, identityStorage, _expandoObjectConverter),
            _eventTypesStorage,
            identityStorage,
            _expandoObjectConverter,
            new JsonSerializerOptions(),
            Substitute.For<ILogger<EventSequenceStorage>>(),
            _schedules)
        {
            BatchRetryTimestamp = BatchRetryTimestamp
        };
    }

    async Task Destroy()
    {
        if (_databaseName is not null)
        {
            await _client.DropDatabaseAsync(_databaseName);
        }
    }

    protected virtual void ConfigureClient(MongoClientSettings settings) { }

    protected EventToAppendToStorage EventAt(EventSequenceNumber sequenceNumber) => EventAt(sequenceNumber, _eventType);

    protected EventToAppendToStorage EventAt(EventSequenceNumber sequenceNumber, EventType eventType) =>
        EventAt(sequenceNumber, eventType, EventSourceType.Default);

    protected EventToAppendToStorage EventAt(EventSequenceNumber sequenceNumber, EventType eventType, EventSourceType eventSourceType) => new(
        sequenceNumber,
        eventSourceType,
        "some-source",
        EventStreamType.All,
        EventStreamId.Default,
        eventType,
        CorrelationId.NotSet,
        [],
        [],
        [],
        DateTimeOffset.UtcNow,
        new ExpandoObject(),
        EventHash.NotSet);
}
