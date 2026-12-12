// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_trying_to_find_root_key_by_child_value;

public class and_child_is_in_nested_array : given.an_in_memory_sink
{
    readonly Guid _rootKey = Guid.NewGuid();
    readonly Guid _configurationId = Guid.NewGuid();
    readonly Guid _hubId = Guid.NewGuid();
    Monads.Option<Key> _result;

    Task Establish() => Store(
        _rootKey,
        ("name", "Simulation Dashboard"),
        ("configurations", new List<object>
        {
            Document(
                ("configurationId", _configurationId),
                ("name", "Config 1"),
                ("hubs", new List<object> { Document(("hubId", _hubId), ("name", "Hub 1")) }))
        }));

    async Task Because() => _result = await _sink.TryFindRootKeyByChildValue(new PropertyPath("configurations.hubs.hubId"), _hubId);

    [Fact] void should_return_the_root_key() => (_result.TryGetValue(out var key) ? key.Value : null).ShouldEqual(_rootKey);
}
