// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Events.EventTypes;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_with_a_default_beyond_double_precision_read_from_mongodb : given.a_generation_with_added_defaults
{
    const string Declared = """{"type":"object","properties":{"name":{"type":"string"},"rate":{"type":"number","format":"decimal","default":123.456789012345678901}}}""";

    JsonSchema _schema;
    AppendedEvent _filled;

    void Establish() => _schema = new EventTypeDefinition(OrderPlaced.Id, EventTypeOwner.Client, false, [new(1, JsonSchema.FromJson(Declared))], [])
        .ToMongoDB().ToDefinition().Generations.Single().Schema;

    void Because() => _filled = _defaults.Fill(EventWith("""{"name":"order"}"""), _schema);

    [Fact] void should_fill_the_content_with_every_declared_digit() => Content(_filled)["rate"].ShouldEqual(123.456789012345678901m);
}
