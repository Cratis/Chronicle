// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

[PerFactSpecificationLifecycle]
public class when_a_client_reconnects_without_adding_properties : given.additive_evolution_enabled
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_leave_the_stored_generation_unchanged(bool sendsProposals)
    {
        const string Schema = """{"type":"object","properties":{"priority":{"type":"integer"},"currency":{"type":"string"},"amount":{"default":null}}}""";
        _definition = StoredEventType("some-event", (1, Schema));
        var registration = sendsProposals
            ? RegistrationWithDefaults(Schema, ("/properties/priority", "0"), ("/properties/currency", "\"NOK\""), ("/properties/amount", "null"))
            : Registration(Schema);

        (await Register(registration)).ShouldBeFalse();

        await _eventTypesStorage.DidNotReceive().TryReplaceSchema(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration>(), Arg.Any<JsonSchema>(), Arg.Any<JsonSchema>());
    }
}
