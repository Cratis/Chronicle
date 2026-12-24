// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Storage.Sql.EventStores.EventTypes.for_EventTypesStorage;

public class when_registering_a_default_beyond_double_precision_again : given.an_event_types_storage
{
    EventTypeRegistrationResult _first;
    EventTypeRegistrationResult _second;

    async Task Because()
    {
        _first = await _storage.RegisterIfAbsent(Registration());
        _second = await _storage.RegisterIfAbsent(Registration());
    }

    [Fact] void should_store_the_first_registration() => _first.Changed.ShouldBeTrue();
    [Fact] void should_accept_the_second_registration() => _second.Conflict.ShouldBeNull();
    [Fact] void should_not_report_a_change() => _second.Changed.ShouldBeFalse();

    static EventTypeToRegister Registration() => new(
        new EventTypeDefinition(
            "event-type-with-a-long-default",
            EventTypeOwner.Client,
            false,
            [new EventTypeGenerationDefinition(EventTypeGeneration.First, JsonSchema.FromJson("""{"type":"object","properties":{"price":{"type":"number","default":123.456789012345678901}}}"""))],
            []),
        EventTypeSource.Code);
}
