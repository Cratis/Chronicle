// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks.Overlays;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_finding_keys_holding_a_child.given;

/// <summary>
/// Two parents whose keys are times half a minute apart. Both hold the removed child, the second also holds one of its own.
/// </summary>
/// <typeparam name="THarness">The <see cref="ISinkHarness"/> supplying the sink under specification.</typeparam>
public abstract class a_sink_with_close_time_keyed_parents<THarness> : a_sink_with_parents_holding_children<THarness>
    where THarness : ISinkHarness, new()
{
    protected const string OnlyOnSecond = "only-on-second";
    protected static readonly Key _first = new(new TimeOnly(23, 59, 0), ArrayIndexers.NoIndexers);
    protected static readonly Key _second = new(new TimeOnly(23, 59, 30), ArrayIndexers.NoIndexers);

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
        await Seed(_second, "second", RemovedChild, OnlyOnSecond);
    }

    protected string TextOf(Key key) => OverlayKeys.Canonical(key, _sink.KeptTime);
}
