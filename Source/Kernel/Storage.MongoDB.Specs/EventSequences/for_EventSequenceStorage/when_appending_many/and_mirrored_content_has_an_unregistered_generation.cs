// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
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

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many;

public class and_mirrored_content_has_an_unregistered_generation : Specification
{
    static readonly EventType _type = new("legacy-event", 2);
    EventSequenceStorage _storage;
    Event _inserted;

    void Establish()
    {
        var client = Substitute.For<IMongoClient>();
        client.Settings.Returns(new MongoClientSettings());
        client.StartSessionAsync().Returns(Substitute.For<IClientSessionHandle>());
        var collection = Substitute.For<IMongoCollection<Event>>();
        collection.InsertManyAsync(Arg.Any<IClientSessionHandle>(), Arg.Any<IEnumerable<Event>>())
            .Returns(call =>
            {
                _inserted = call.Arg<IEnumerable<Event>>().Single();
                return Task.CompletedTask;
            });

        var database = Substitute.For<IEventStoreNamespaceDatabase>();
        database.Client.Returns(client);
        database.GetEventSequenceCollectionFor(EventSequenceId.Log).Returns(collection);
        var types = Substitute.For<IEventTypesStorage>();
        types.GetFor(_type.Id, _type.Generation)
            .Returns(Task.FromException<EventTypeSchema>(new MissingEventSchemaForEventType("store", _type.Id, _type.Generation)));
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _storage = new(
            "store",
            "rehearsal",
            EventSequenceId.Log,
            database,
            Substitute.For<IEventConverter>(),
            types,
            identities,
            new Json.ExpandoObjectConverter(new TypeFormats()),
            new JsonSerializerOptions(),
            Substitute.For<ILogger<EventSequenceStorage>>());
    }

    async Task Because()
    {
        var content = new ExpandoObject();
        var properties = (IDictionary<string, object?>)content;
        properties["value"] = "legacy";
        properties["amount"] = 12.5;
        var mirrored = new EventToAppendToStorage(0, EventSourceType.Default, "source", EventStreamType.All, EventStreamId.Default, _type, CorrelationId.NotSet, [], [], [], DateTimeOffset.UnixEpoch, content, "hash");

        (await _storage.AppendMany([mirrored])).IsSuccess.ShouldBeTrue();
    }

    [Fact] void should_write_the_original_content_for_that_generation() =>
        _inserted.Content["2"].ShouldEqual(BsonDocument.Parse("""{"value":"legacy","amount":12.5}"""));
}
