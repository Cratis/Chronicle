// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Events.EventTypes;
using MongoDB.Bson;
using StoredEventType = Cratis.Chronicle.Storage.MongoDB.Events.EventTypes.EventType;

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar.given;

/// <summary>
/// Keeps the event type as the MongoDB document the provider writes, so every read goes through BSON.
/// </summary>
public class an_event_type_stored_in_mongodb : additive_evolution_enabled
{
    protected const string WithPrice = """{"type":"object","properties":{"name":{"type":"string"},"price":{"type":"number"}}}""";
    protected const string WithDefault = """{"type":"object","properties":{"name":{"type":"string"},"price":{"type":"number","default":0.1}}}""";
    protected StoredEventType _stored;

    void Establish()
    {
        Store(Original);
        _eventTypesStorage.GetAllDefinitions().Returns(_ => new[] { _stored.ToDefinition() });
        _eventTypesStorage.TryReplaceSchema(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration>(), Arg.Any<JsonSchema>(), Arg.Any<JsonSchema>())
            .Returns(call =>
            {
                if (_stored.Schemas["1"] != BsonDocument.Parse(call.ArgAt<JsonSchema>(2).ToJson()))
                {
                    return false;
                }

                _stored.Schemas["1"] = BsonDocument.Parse(call.ArgAt<JsonSchema>(3).ToJson());
                return true;
            });
    }

    protected void Store(string schema) => _stored = StoredEventType("some-event", (1, schema)).ToMongoDB();

    protected async Task<bool> RegisterAgain(EventTypeRegistration registration)
    {
        _eventTypesStorage.ClearReceivedCalls();
        return await Register(registration);
    }

    protected Task<bool> ShouldNotReplaceTheSchema() =>
        _eventTypesStorage.DidNotReceive().TryReplaceSchema(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration>(), Arg.Any<JsonSchema>(), Arg.Any<JsonSchema>());
}
