// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_trying_to_find_root_key_by_child_value;

public class and_child_is_in_single_level_array : given.an_in_memory_sink
{
    readonly Guid _rootKey = Guid.NewGuid();
    readonly Guid _childKey = Guid.NewGuid();
    Monads.Option<Key> _result;

    Task Establish() => Store(
        _rootKey,
        ("name", "Root Document"),
        ("children", new List<object> { Document(("childId", _childKey), ("name", "Child 1")) }));

    async Task Because() => _result = await _sink.TryFindRootKeyByChildValue(new PropertyPath("children.childId"), _childKey);

    [Fact] void should_return_the_root_key() => (_result.TryGetValue(out var key) ? key.Value : null).ShouldEqual(_rootKey);
}
