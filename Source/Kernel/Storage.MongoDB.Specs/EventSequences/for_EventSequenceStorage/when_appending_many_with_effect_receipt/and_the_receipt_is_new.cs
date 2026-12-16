// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many_with_effect_receipt;

public class and_the_receipt_is_new : when_getting_an_effect_receipt.given.a_receipt_lookup
{
    IClientSessionHandle _session;
    EventToAppendToStorage _event;
    EffectReceipt _receipt;
    EffectReceiptWriteResult _outcome;

    void Establish()
    {
        var client = Substitute.For<IMongoClient>();
        client.Settings.Returns(MongoClientSettings.FromConnectionString("mongodb://localhost:27017/?readConcernLevel=linearizable&w=2"));
        _database.Client.Returns(client);
        _session = Substitute.For<IClientSessionHandle>();
        client.StartSessionAsync(Arg.Any<ClientSessionOptions>(), Arg.Any<CancellationToken>()).Returns(_session);

        var type = new EventType("event", EventTypeGeneration.First);
        _eventTypesStorage.GetFor(type.Id, Arg.Any<EventTypeGeneration?>()).Returns(new EventTypeSchema(type, EventTypeOwner.None, EventTypeSource.Unknown, new JsonSchema()));
        _expandoObjectConverter.ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<JsonSchema>()).Returns(new JsonObject());
        _event = new(0, EventSourceType.Default, "source", EventStreamType.All, EventStreamId.Default, type, CorrelationId.NotSet, [], [], [], DateTimeOffset.UnixEpoch, new ExpandoObject(), EventHash.NotSet);
        _receipt = new(ReceiptId, new("occurrence", 1), EffectOutcome.Appended, _eventSequenceId, _event.SequenceNumber, _event.SequenceNumber, [], null, DateTimeOffset.UnixEpoch);
    }

    async Task Because() => _outcome = await _storage.AppendManyWithEffectReceipt([_event], _receipt);

    [Fact]
    void should_start_with_event_data_consistency() => _session.Received(1).StartTransaction(Arg.Is<TransactionOptions>(options =>
        ReadPreference.Primary.Equals(options.ReadPreference) &&
        ReadConcern.Majority.Equals(options.ReadConcern) &&
        new WriteConcern(2).Equals(options.WriteConcern)));

    [Fact] void should_record_the_effect() => _outcome.ShouldEqual(EffectReceiptWriteResult.Written);
}
