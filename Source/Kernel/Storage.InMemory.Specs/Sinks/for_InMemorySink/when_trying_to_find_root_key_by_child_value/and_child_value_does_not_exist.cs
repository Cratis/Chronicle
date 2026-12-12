// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_trying_to_find_root_key_by_child_value;

public class and_child_value_does_not_exist : given.an_in_memory_sink
{
    Monads.Option<Key> _result;

    Task Establish() => Store(
        Guid.NewGuid(),
        ("name", "Root Document"),
        ("children", new List<object> { Document(("childId", Guid.NewGuid()), ("name", "Child 1")) }));

    async Task Because() => _result = await _sink.TryFindRootKeyByChildValue(new PropertyPath("children.childId"), Guid.NewGuid());

    [Fact] void should_return_no_value() => _result.HasValue.ShouldBeFalse();
}
