// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_keys_holding_a_child;

public abstract class and_the_parents_have_close_time_keys<THarness> : given.a_sink_with_close_time_keyed_parents<THarness>
    where THarness : ISinkHarness, new()
{
    List<object?> _marksRead;

    async Task Because()
    {
        _keys = await _sink.FindKeysHoldingChild(Removal());
        _marksRead = [];
        foreach (var key in _keys)
        {
            _marksRead.Add((await _sink.FindOrDefault(key) as IDictionary<string, object?>)?["lastUpdated"]);
        }
    }

    [Fact] public void should_find_the_parents_by_the_keys_they_were_written_with() => _keys.Select(TextOf).Order().ShouldEqual(new[] { TextOf(_first), TextOf(_second) }.Order());
    [Fact] public void should_read_each_parent_by_the_key_found() => _marksRead.ShouldContainOnly("first", "second");
}
