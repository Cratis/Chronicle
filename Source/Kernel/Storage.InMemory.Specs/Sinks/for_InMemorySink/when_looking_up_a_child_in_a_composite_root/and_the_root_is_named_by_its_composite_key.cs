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
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_looking_up_a_child_in_a_composite_root;

public class and_the_root_is_named_by_its_composite_key : Specification
{
    const string Children = "children";
    const string ChildId = "childId";
    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "children": { "type": "array", "items": { "type": "object", "properties": { "childId": { "type": "string" } } } }
          }
        }
        """;

    InMemorySink _sink;
    Option<Key> _found;
    Option<Key> _foundWithPartsReordered;
    bool _foundInRootNotHoldingIt;

    async Task Establish()
    {
        _sink = new InMemorySink(CreateReadModelDefinition(), Substitute.For<ITypeFormats>());
        await SeedRoot(Root("tenant-1", "first"), "shared");
        await SeedRoot(Root("tenant-1", "second"), "only-second");
    }

    async Task Because()
    {
        _found = await _sink.TryFindRootKeyByChildValueInRoot(new PropertyPath($"{Children}.{ChildId}"), "shared", new Key(Root("tenant-1", "first"), ArrayIndexers.NoIndexers));
        _foundWithPartsReordered = await _sink.TryFindRootKeyByChildValueInRoot(new PropertyPath($"{Children}.{ChildId}"), "shared", new Key(RootWithNameFirst("tenant-1", "first"), ArrayIndexers.NoIndexers));
        _foundInRootNotHoldingIt = (await _sink.TryFindRootKeyByChildValueInRoot(new PropertyPath($"{Children}.{ChildId}"), "shared", new Key(Root("tenant-1", "second"), ArrayIndexers.NoIndexers))).HasValue;
    }

    [Fact] void should_find_the_root_holding_the_child() => _found.HasValue.ShouldBeTrue();
    [Fact] void should_return_the_key_the_root_is_stored_under() => (_found.TryGetValue(out var key) ? key.Value : null).ShouldEqual(_sink.GetKeyValue(new Key(Root("tenant-1", "first"), ArrayIndexers.NoIndexers)));
    [Fact] void should_find_the_root_when_its_key_parts_come_in_another_order() => _foundWithPartsReordered.HasValue.ShouldBeTrue();
    [Fact] void should_not_find_the_child_in_a_root_that_does_not_hold_it() => _foundInRootNotHoldingIt.ShouldBeFalse();

    static ExpandoObject Root(string tenant, string name)
    {
        var root = new ExpandoObject();
        var parts = (IDictionary<string, object?>)root;
        parts["tenant"] = tenant;
        parts["name"] = name;
        return root;
    }

    static ExpandoObject RootWithNameFirst(string tenant, string name)
    {
        var root = new ExpandoObject();
        var parts = (IDictionary<string, object?>)root;
        parts["name"] = name;
        parts["tenant"] = tenant;
        return root;
    }

    static IChangeset<AppendedEvent, ExpandoObject> Changeset(Change[] changes)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns(changes);
        return changeset;
    }

    static ReadModelDefinition CreateReadModelDefinition() =>
        new(
            "parents",
            "parents",
            "Parents",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromJson(SchemaJson) },
            []);

    Task SeedRoot(ExpandoObject root, string childId)
    {
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)[ChildId] = childId;
        Change[] changes =
        [
            new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference(new PropertyPath(Children), null, new List<ExpandoObject> { child })])
        ];
        return _sink.ApplyChanges(new Key(root, ArrayIndexers.NoIndexers), Changeset(changes), 1UL);
    }
}
