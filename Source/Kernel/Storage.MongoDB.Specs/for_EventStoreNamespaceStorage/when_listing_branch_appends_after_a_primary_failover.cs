// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Arc.MongoDB;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreNamespaceStorage;

public class when_listing_branch_appends_after_a_primary_failover(given.BranchMergeReplicaSet replicaSet)
    : Specification, IClassFixture<given.BranchMergeReplicaSet>
{
    static readonly EventSequenceId _sequence = "orders";
    static readonly EventType _eventType = new("order-placed", EventTypeGeneration.First);
    static readonly EventSourceId _order = "order-1";
    readonly string _database = MongoDBSpecDatabaseNames.New();
    BsonValue? _registrationConcern;
    IEnumerable<EventSequenceId> _listed;
    IReadOnlyCollection<AppendedEvent> _events;

    async Task Because()
    {
        var originalPrimary = await replicaSet.Primary(observe: command =>
        {
            if (command.CommandName == "update" && command.Command["update"].AsString == WellKnownCollectionNames.EventSequences)
            {
                _registrationConcern = command.Command.GetValue("writeConcern", new BsonDocument()).AsBsonDocument.GetValue("w", BsonNull.Value);
            }
        });
        var original = NamespaceOn(originalPrimary).GetEventSequence(_sequence);
        var registration = new Chronicle.Storage.EventSequences.EventSequenceState();
        await EventSequence.SaveBranchSequenceRegistration(registration, () => original.SaveState(registration));

        // Fail over between registration and append. A later snapshot must not be needed to rediscover this sequence.
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await originalPrimary.GetDatabase("admin").RunCommandAsync<BsonDocument>(
            new BsonDocument { { "replSetStepDown", 60 }, { "force", true } }, cancellationToken: deadline.Token);
        var newPrimary = await replicaSet.Primary(excluding: originalPrimary.Settings.Server);
        var recovered = NamespaceOn(newPrimary);
        var appended = await recovered.GetEventSequence(_sequence).AppendMany([
            new(EventSequenceNumber.First, EventSourceType.Default, _order, EventStreamType.All, EventStreamId.Default, _eventType, CorrelationId.NotSet, [], [], [], DateTimeOffset.UnixEpoch, new ExpandoObject(), EventHash.NotSet)]);
        if (!appended.TryGetResult(out _)) throw new InvalidOperationException("The branch event was not acknowledged.");

        _listed = await recovered.GetEventSequences();
        using var cursor = await recovered.GetEventSequence(_sequence).GetFromSequenceNumber(EventSequenceNumber.First);
        var events = new List<AppendedEvent>();
        while (await cursor.MoveNext()) events.AddRange(cursor.Current);
        _events = events;
    }

    [Fact] void should_register_the_sequence_with_majority_write_concern() => _registrationConcern.ShouldEqual(new BsonString("majority"));
    [Fact] void should_discover_the_sequence_on_the_new_primary() => _listed.ShouldEqual([_sequence]);
    [Fact] void should_read_the_acknowledged_event_from_the_new_primary() => _events.Select(e => e.Context.EventSourceId).ShouldEqual([_order]);

    EventStoreNamespaceStorage NamespaceOn(MongoClient client)
    {
        const string Store = "store";
        var scope = BranchScope.ForRehearsal("namespace", "merge-test");
        var connections = Substitute.For<IMongoDBStorageConnections>();
        connections.GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), Store, scope.ScopedNamespace)
            .Returns(client.GetDatabase(_database));
        var database = new EventStoreNamespaceDatabase(Store, scope.ScopedNamespace, Substitute.For<IMongoDBClientManager>(), Options.Create(new MongoDBOptions()), connections: connections);
        var eventTypes = Substitute.For<IEventTypesStorage>();
        eventTypes.GetFor(_eventType.Id, _eventType.Generation).Returns(new EventTypeSchema(_eventType, EventTypeOwner.None, EventTypeSource.Code, new JsonSchema()));
        var converter = Substitute.For<Json.IExpandoObjectConverter>();
        converter.ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<JsonSchema>()).Returns(new JsonObject());
        converter.ToExpandoObject(Arg.Any<JsonObject>(), Arg.Any<JsonSchema>()).Returns(new ExpandoObject());
        return new(
            Store,
            scope.ScopedNamespace,
            database,
            eventTypes,
            converter,
            new JsonSerializerOptions(),
            Substitute.For<ISinks>(),
            new InMemoryJobsStorage(Substitute.For<IJobTypes>()),
            Options.Create(new ChronicleOptions()),
            NullLoggerFactory.Instance);
    }
}
