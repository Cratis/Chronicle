// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value.given;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_finding_root_by_child_value;

public class and_a_guid_is_looked_up_by_its_text : a_sink_with_children
{
    readonly Guid _guid = Guid.NewGuid();
    Option<Key> _result;

    void Establish() => StoreChild("parent", _guid);

    async Task Because() => _result = await _sink.TryFindRootKeyByChildValue("[children].childId", _guid.ToString());

    [Fact] void should_resolve_the_root() => _result.ShouldEqual(new Option<Key>(new Key("parent", ArrayIndexers.NoIndexers)));
}
