// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending;

public class and_an_older_client_omits_an_in_place_addition : given.an_event_sequence
{
    AppendResult _result;

    void Establish()
    {
        var original = JsonSchema.FromJson("""{"type":"object"}""");
        var incoming = JsonSchema.FromJson("""{"type":"object","required":["quantity"],"properties":{"quantity":{"type":"integer","default":42}}}""");
        var evolved = SchemaEvolution.KeepAdditionsOptional(original, incoming);
        _eventTypesStorage.GetFor(_eventType.Id, _eventType.Generation)
            .Returns(new EventTypeSchema(_eventType, EventTypeOwner.Client, EventTypeSource.Code, evolved));
    }

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_append_the_event() => _result.IsSuccess.ShouldBeTrue();
}
