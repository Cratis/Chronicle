// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_of_a_generation_without_defaults : given.a_generation_with_added_defaults
{
    static readonly JsonSchema _withoutDefaults = JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string"},"address":{"type":"object","properties":{"city":{"type":"string"}}}}}""");
    AppendedEvent _stored;
    AppendedEvent _result;

    void Establish() => _stored = EventWith("""{"name":"order"}""");

    void Because() => _result = _defaults.Fill(_stored, _withoutDefaults);

    [Fact] void should_pass_the_event_through() => _result.ShouldBeSame(_stored);
}
