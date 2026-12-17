// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_stored_before_the_additions : given.a_generation_with_added_defaults
{
    AppendedEvent _stored;
    AppendedEvent _result;

    void Establish() => _stored = EventWith("""{"name":"order","address":{"city":"Oslo"},"lines":[{"sku":"a"},{"sku":"b","unit":"box"}]}""");

    void Because() => _result = _defaults.Fill(_stored, Schema);

    [Fact] void should_fill_the_top_level_default() => Content(_result)["quantity"].ShouldEqual(42);
    [Fact] void should_fill_the_nested_default() => Nested(Content(_result)["address"])["country"].ShouldEqual("NO");
    [Fact] void should_fill_the_default_of_an_array_item() => Line(_result, 0)["unit"].ShouldEqual("each");
    [Fact] void should_keep_a_stored_value() => Line(_result, 1)["unit"].ShouldEqual("box");
    [Fact] void should_not_fill_a_protected_property() => Content(_result).ContainsKey("token").ShouldBeFalse();
    [Fact] void should_leave_the_stored_event_as_it_was() => Content(_stored).ContainsKey("quantity").ShouldBeFalse();
}
