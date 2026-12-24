// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Events.EventTypes;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using EventType = Cratis.Chronicle.Concepts.Events.EventType;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypesStorage;

[Collection(MongoDBCollection.Name)]
public class when_registering_a_number_with_too_many_digits(MongoDBFixture fixture) : given.an_event_types_storage(fixture)
{
    const string TooLong = "0.12345678901234567890123456789012345";
    Exception _single;
    Exception _batch;
    Exception _conditional;
    Exception _example;
    long _storedAfterRefusals;

    async Task Because()
    {
        var schema = SchemaWith("default", TooLong);
        var registration = new EventTypeToRegister(new(_eventTypeId, EventTypeOwner.Client, false, [new(EventTypeGeneration.First, schema)], []), EventTypeSource.Code);
        _single = await Catch.Exception(() => _storage.Register(new EventType(_eventTypeId, EventTypeGeneration.First), schema));
        _batch = await Catch.Exception(() => _storage.Register([registration]));
        _conditional = await Catch.Exception(() => _storage.RegisterIfAbsent(registration));
        _storedAfterRefusals = await _storedDocuments.CountDocumentsAsync(new BsonDocument());
        _example = await Catch.Exception(() => _storage.Register(new EventType("with-an-example", EventTypeGeneration.First), SchemaWith("examples", $"[{TooLong}]")));
    }

    [Fact] void should_refuse_a_single_registration() => _single.ShouldBeOfExactType<EventTypeSchemaNumberNotSupported>();
    [Fact] void should_refuse_a_batch() => _batch.ShouldBeOfExactType<EventTypeSchemaNumberNotSupported>();
    [Fact] void should_refuse_a_conditional_registration() => _conditional.ShouldBeOfExactType<EventTypeSchemaNumberNotSupported>();
    [Fact] void should_name_the_property() => _single.Message.ShouldContain("$.properties.price.default");
    [Fact] void should_say_how_many_digits_are_supported() => _single.Message.ShouldContain("34");
    [Fact] void should_not_store_anything() => _storedAfterRefusals.ShouldEqual(0);
    [Fact] void should_accept_it_in_an_example() => _example.ShouldBeNull();

    static JsonSchema SchemaWith(string keyword, string value) =>
        JsonSchema.FromJson($$$$"""{"type":"object","properties":{"price":{"type":"number","{{{{keyword}}}}":{{{{value}}}}}}}""");
}
