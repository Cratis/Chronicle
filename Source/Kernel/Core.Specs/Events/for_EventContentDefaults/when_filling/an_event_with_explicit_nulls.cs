// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_with_explicit_nulls : given.a_generation_with_added_defaults
{
    AppendedEvent _stored;
    AppendedEvent _result;

    void Establish() => _stored = EventWith("""{"name":"order","quantity":null,"address":{"city":"Oslo","country":null},"lines":[{"sku":"a","unit":null}]}""");

    void Because() => _result = _defaults.Fill(_stored, Schema);

    [Fact] void should_keep_the_top_level_null() => Content(_result)["quantity"].ShouldBeNull();
    [Fact] void should_keep_the_nested_null() => Nested(Content(_result)["address"])["country"].ShouldBeNull();
    [Fact] void should_keep_the_null_of_an_array_item() => Line(_result, 0)["unit"].ShouldBeNull();
}
