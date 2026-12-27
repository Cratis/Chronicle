// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_the_definition_changes;

public class outside_a_window : Specification
{
    ISinks _sinks;
    ReadModelDefinition _original;
    ReadModelDefinition _changed;
    Key _key;
    ExpandoObject? _result;

    async Task Establish()
    {
        _original = new(
            "things",
            "things",
            "Things",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.InMemory),
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                [ReadModelGeneration.First] = JsonSchema.FromJson("""{ "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string" } } }""")
            },
            []);
        _changed = _original with { Indexes = [new IndexDefinition("name")] };
        _key = new("thing", ArrayIndexers.NoIndexers);
        _sinks = new Chronicle.Storage.Sinks.Sinks("store", "namespace", new KnownInstancesOf<ISinkFactory>([new InMemorySinkFactory(new TypeFormats())]));
        await _sinks.GetProvenance(_original).CompleteInventory(false);

        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns([new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference(new PropertyPath("name"), null, "Thing")])]);
        await (await _sinks.GetFor(_original)).ApplyChanges(_key, changeset, 1UL);
    }

    async Task Because() => _result = await (await _sinks.GetFor(_changed)).FindOrDefault(_key);

    [Fact] void should_keep_the_documents() => _result.ShouldNotBeNull();
}
