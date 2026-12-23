// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypesStorage;

[Collection(MongoDBCollection.Name)]
public class when_reregistering_a_migration_with_a_decimal_number(MongoDBFixture fixture) : given.a_populated_migration_chain(fixture)
{
    EventTypeDefinition _definition;
    IEnumerable<EventTypeId> _changed;

    async Task Establish()
    {
        _definition = _chain with
        {
            Id = "event-type-with-a-decimal-migration",
            Migrations =
            [
                new(1, 2, [], new JsonObject { ["rate"] = JsonNode.Parse("0.1") }, []),
                new(2, 3, [], new JsonObject { ["three"] = "two" }, [])
            ]
        };
        await RegisterBatch(_definition);
    }

    async Task Because() => _changed = await RegisterBatch(_definition);

    [Fact] void should_not_report_a_change() => _changed.ShouldBeEmpty();
}
