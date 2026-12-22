// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_twice : given.a_generation_with_added_defaults
{
    AppendedEvent _filled;
    AppendedEvent _result;

    void Establish() => _filled = _defaults.Fill(EventWith("""{"name":"order","address":{"city":"Oslo"},"lines":[{"sku":"a"}]}"""), Schema);

    void Because() => _result = _defaults.Fill(_filled, Schema);

    [Fact] void should_pass_the_filled_event_through() => _result.ShouldBeSame(_filled);
}
