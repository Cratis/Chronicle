// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value.given;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value;

public class and_two_roots_hold_different_composite_keys : a_sink_with_children
{
    Option<Key> _result;

    void Establish()
    {
        StoreChild("first", new { region = "north", number = 1 }.AsExpandoObject());
        StoreChild("second", new { region = "north", number = 2 }.AsExpandoObject());
    }

    async Task Because() => _result = await _sink.TryFindRootKeyByChildValue("[children].childId", new { Number = 2, Region = "north" }.AsExpandoObject());

    [Fact] void should_resolve_only_the_root_with_the_matching_child() => _result.ShouldEqual(new Option<Key>(new Key("second", ArrayIndexers.NoIndexers)));
}
