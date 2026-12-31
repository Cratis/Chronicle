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

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child;

public abstract class with_unreadable_tenants<THarness> : Specification
    where THarness : ISinkHarness, new()
{
    const string FirstTenant = "not-a-guid";
    const string SecondTenant = "also-not-a-guid";
    const string Schema = """
        {
          "type":"object",
          "properties": {
            "id": {"type":"string"},
            "children": {"type":"array", "items": {"type":"object", "properties": {
              "key": {"type":"object", "properties": {
                "id": {"type":"string"},
                "tenant": {"type":"string", "format":"guid"}
              }},
              "name": {"type":"string"}
            }}}
          }
        }
        """;

    protected static readonly Key _root = new("root", ArrayIndexers.NoIndexers);
    protected readonly THarness _harness = new();
    protected ISink _sink;

    (string Tenant, string Name)[] _afterAdd;
    (string Tenant, string Name)[] _afterUpdate;
    (string Tenant, string Name)[] _afterRemove;

    [Fact] public void should_store_both_unreadable_tenants() => _afterAdd.ShouldEqual<IEnumerable<(string, string)>>([(FirstTenant, "first"), (SecondTenant, "second")]);
    [Fact] public void should_update_only_the_matching_child() => _afterUpdate.ShouldEqual<IEnumerable<(string, string)>>([(FirstTenant, "updated"), (SecondTenant, "second")]);
    [Fact] public void should_remove_only_the_matching_child() => _afterRemove.ShouldEqual<IEnumerable<(string, string)>>([(SecondTenant, "second")]);

    protected abstract Task<(string Tenant, string Name)[]> ReadChildren();

    protected virtual Task<ExpandoObject?> ReadInitialState() => Task.FromResult<ExpandoObject?>(null);

    static ExpandoObject Document(params (string Name, object Value)[] properties)
    {
        var result = new ExpandoObject();
        var members = (IDictionary<string, object?>)result;
        foreach (var (name, value) in properties)
        {
            members[name] = value;
        }

        return result;
    }

    static Key WithChild(ExpandoObject key) => new(_root.Value, new ArrayIndexers([new ArrayIndexer("[children]", "key", key)]));

    async Task Establish()
    {
        var definition = new ReadModelDefinition(
            "parents",
            "parents",
            "Parents",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(Schema) },
            []);
        _sink = _harness.CreateSink(definition);
    }

    async Task Because()
    {
        var firstKey = Document(("id", "z"), ("tenant", FirstTenant));
        var secondKey = Document(("id", "z"), ("tenant", SecondTenant));
        var first = Document(("key", firstKey), ("name", "first"));
        var second = Document(("key", secondKey), ("name", "second"));
        var firstPlacement = WithChild(firstKey);
        var secondPlacement = WithChild(secondKey);

        await Write(_root, 1, new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("children", null, new List<ExpandoObject>())]));
        await Write(firstPlacement, 2, new ChildAdded(first, "[children]", "key", firstKey, firstPlacement.ArrayIndexers));
        await Write(secondPlacement, 3, new ChildAdded(second, "[children]", "key", secondKey, secondPlacement.ArrayIndexers));
        _afterAdd = await ReadChildren();

        await Write(firstPlacement, 4, new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("[children].name", "first", "updated", firstPlacement.ArrayIndexers)]));
        _afterUpdate = await ReadChildren();

        await Write(firstPlacement, 5, new ChildRemoved(first, "[children]", "key", firstKey));
        _afterRemove = await ReadChildren();
    }

    void Destroy() => _harness.Dispose();

    async Task Write(Key key, EventSequenceNumber sequence, Change change)
    {
        var initialState = await ReadInitialState() ?? new ExpandoObject();
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(initialState);
        changeset.Changes.Returns([change]);
        (await _sink.ApplyChanges(key, changeset, sequence)).ShouldBeEmpty();
    }
}
