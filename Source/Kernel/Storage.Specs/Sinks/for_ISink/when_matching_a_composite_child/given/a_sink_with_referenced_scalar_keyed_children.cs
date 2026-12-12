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

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

/// <summary>
/// A sink whose children are keyed by a single Guid and whose collection is a reference to an array definition. The
/// engine hands such an identifier over as it arrived, which is text.
/// </summary>
/// <typeparam name="THarness">The harness supplying the sink.</typeparam>
public abstract class a_sink_with_referenced_scalar_keyed_children<THarness> : Specification
    where THarness : ISinkHarness, new()
{
    protected const string Items = "[items]";
    protected const string Identifier = "id";
    protected const string Parent = "parent";
    protected const string Target = "target";
    protected const string Sibling = "sibling";

    const string SchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Item": {
              "type": "object",
              "properties": {
                "id": { "type": "string", "format": "guid" },
                "name": { "type": "string" }
              }
            },
            "Items": { "type": "array", "items": { "$ref": "#/definitions/Item" } }
          },
          "properties": {
            "id": { "type": "string" },
            "lastUpdated": { "type": "string" },
            "items": { "$ref": "#/definitions/Items" }
          }
        }
        """;

    protected static readonly Guid G1 = new("00000000-0000-0000-0000-000000000001");
    protected static readonly Guid G2 = new("00000000-0000-0000-0000-000000000002");

    protected THarness _harness;
    protected ISink _sink;

    /// <summary>
    /// Creates the harness supplying the implementation under specification.
    /// </summary>
    /// <returns>The harness to run the contract through.</returns>
    protected virtual THarness CreateHarness() => new();

    protected static Key Root() => new(Parent, ArrayIndexers.NoIndexers);

    protected async Task<string[]> ItemNames()
    {
        var state = (await _sink.FindOrDefault(Root()))!;
        return ((IEnumerable<object>)((IDictionary<string, object?>)state)["items"]!)
            .Cast<IDictionary<string, object?>>()
            .Select(item => (string)item["name"]!)
            .ToArray();
    }

    protected async Task Apply(Key key, Change change)
    {
        var state = (await _sink.FindOrDefault(Root()))!;
        await _sink.ApplyChanges(key, Changeset(state, change), 10UL);
    }

    async Task Establish()
    {
        _harness = CreateHarness();
        var definition = new ReadModelDefinition(
            "parents",
            "parents",
            "Parents",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(SchemaJson) },
            []);
        _sink = _harness.CreateSink(definition);

        var state = new ExpandoObject();
        var initial = new PropertiesChanged<ExpandoObject>(state, [
            new PropertyDifference("lastUpdated", null, "initial"),
            new PropertyDifference("items", null, new List<ExpandoObject>())
        ]);
        await _sink.ApplyChanges(Root(), Changeset(state, initial), 1UL);
        await Add(Target, G1, 2UL);
        await Add(Sibling, G2, 3UL);
    }

    void Destroy() => _harness.Dispose();

    static IChangeset<AppendedEvent, ExpandoObject> Changeset(ExpandoObject state, Change change)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(state);
        changeset.Changes.Returns([change]);
        return changeset;
    }

    async Task Add(string name, Guid id, ulong sequenceNumber)
    {
        var state = (await _sink.FindOrDefault(Root()))!;
        var item = new ExpandoObject();
        var members = (IDictionary<string, object?>)item;
        members[Identifier] = id.ToString();
        members["name"] = name;
        var indexers = new ArrayIndexers([new ArrayIndexer(Items, Identifier, id.ToString())]);
        await _sink.ApplyChanges(new Key(Parent, indexers), Changeset(state, new ChildAdded(item, Items, Identifier, id.ToString(), indexers)), sequenceNumber);
    }
}
