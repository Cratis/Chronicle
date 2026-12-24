// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_keys_holding_a_child;

public abstract class and_the_parents_have_close_time_keys<THarness> : given.a_sink_with_parents_holding_children<THarness>
    where THarness : ISinkHarness, new()
{
    static readonly Key _first = new(new TimeOnly(23, 59, 0), ArrayIndexers.NoIndexers);
    static readonly Key _second = new(new TimeOnly(23, 59, 30), ArrayIndexers.NoIndexers);
    List<object?> _marksRead;

    protected override string SchemaJson => """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string", "format": "time" },
            "lastUpdated": { "type": "string" },
            "children": { "type": "array", "items": { "type": "object", "properties": { "childId": { "type": "string" } } } }
          }
        }
        """;

    async Task Establish()
    {
        _harness = CreateHarness();
        _sink = _harness.CreateSink(CreateReadModelDefinition());
        await Seed(_first, "first", RemovedChild);
        await Seed(_second, "second", RemovedChild);
    }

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

    string TextOf(Key key) => OverlayKeys.Canonical(key, _sink.KeptTime);
}
