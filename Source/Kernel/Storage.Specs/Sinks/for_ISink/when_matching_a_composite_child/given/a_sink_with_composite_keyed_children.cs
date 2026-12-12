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
/// A sink whose children were added through the child write path with materialized composite identifiers.
/// </summary>
/// <typeparam name="THarness">The harness supplying the sink.</typeparam>
public abstract class a_sink_with_composite_keyed_children<THarness> : Specification
    where THarness : ISinkHarness, new()
{
    protected const string Children = "[children]";
    protected const string Identifier = "key";
    protected const string ChildPath = "[children].key";
    protected const string First = "first";
    protected const string Second = "second";
    protected const string Other = "other";
    protected const string Target = "target";
    protected const string Sibling = "sibling";
    protected const string Updated = "updated";

    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "lastUpdated": { "type": "string" },
            "children": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "key": {
                    "type": "object",
                    "properties": {
                      "id": { "type": "string" },
                      "tenant": { "type": "string", "format": "guid" }
                    }
                  },
                  "name": { "type": "string" }
                }
              }
            }
          }
        }
        """;

    protected static readonly Guid G1 = new("00000000-0000-0000-0000-000000000001");
    protected static readonly Guid G2 = new("00000000-0000-0000-0000-000000000002");
    protected static readonly Guid G3 = new("00000000-0000-0000-0000-000000000003");
    protected static readonly Guid G9 = new("00000000-0000-0000-0000-000000000009");

    protected virtual string Schema => SchemaJson;

    protected THarness _harness;
    protected ISink _sink;

    /// <summary>
    /// Creates the harness supplying the implementation under specification.
    /// </summary>
    /// <returns>The harness to run the contract through.</returns>
    protected virtual THarness CreateHarness() => new();

    protected static ExpandoObject KeyParts(params (string Name, object Value)[] parts)
    {
        var key = new ExpandoObject();
        var members = (IDictionary<string, object?>)key;
        foreach (var (name, value) in parts)
        {
            members[name] = value;
        }

        return key;
    }

    protected static ExpandoObject Child(string name, ExpandoObject key) => KeyParts((Identifier, key), ("name", name));

    protected static Key Root(string root) => new(root, ArrayIndexers.NoIndexers);

    protected static ArrayIndexers Indexers(ExpandoObject key) => new([new ArrayIndexer(Children, Identifier, key)]);

    protected static ChildRemovedFromAll Removal(ExpandoObject key) => new(Children, Identifier, key, ArrayIndexers.NoIndexers);

    protected static ExpandoObject TargetKey(bool reordered) => reordered
        ? KeyParts(("tenant", G1), ("id", "a"))
        : KeyParts(("id", "a"), ("tenant", G1.ToString()));

    protected async Task<string[]> ChildNames(string parent)
    {
        var state = (await _sink.FindOrDefault(Root(parent)))!;
        return ((IEnumerable<object>)((IDictionary<string, object?>)state)["children"]!)
            .Cast<IDictionary<string, object?>>()
            .Select(child => (string)child["name"]!)
            .ToArray();
    }

    protected async Task Apply(Key root, Change change)
    {
        var state = (await _sink.FindOrDefault(Root((string)root.Value)))!;
        await _sink.ApplyChanges(root, Changeset(state, change), 10UL);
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
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(Schema) },
            []);
        _sink = _harness.CreateSink(definition);
        await Seed(First, (Target, KeyParts(("id", "a"), ("tenant", G1))), (Sibling, KeyParts(("id", "a"), ("tenant", G2))));
        await Seed(Second, (Target, KeyParts(("id", "a"), ("tenant", G1))));
        await Seed(
            Other,
            ("other-child", KeyParts(("id", "b"), ("tenant", G1))),
            ("extra-part", KeyParts(("id", "c"), ("tenant", G1), ("extra", "x"))),
            ("id-only", KeyParts(("id", "d"))),
            ("tenant-only", KeyParts(("tenant", G3))));
    }

    void Destroy() => _harness.Dispose();

    static IChangeset<AppendedEvent, ExpandoObject> Changeset(ExpandoObject state, Change change)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(state);
        changeset.Changes.Returns([change]);
        return changeset;
    }

    async Task Seed(string parent, params (string Name, ExpandoObject Key)[] children)
    {
        var state = new ExpandoObject();
        var initial = new PropertiesChanged<ExpandoObject>(state, [
            new PropertyDifference("lastUpdated", null, "initial"),
            new PropertyDifference("children", null, new List<ExpandoObject>())
        ]);
        await _sink.ApplyChanges(Root(parent), Changeset(state, initial), 1UL);
        foreach (var (index, (name, key)) in children.Index())
        {
            state = (await _sink.FindOrDefault(Root(parent)))!;
            var indexers = Indexers(key);
            var added = new ChildAdded(Child(name, key), Children, Identifier, key, indexers);
            await _sink.ApplyChanges(new Key(parent, indexers), Changeset(state, added), (ulong)index + 2);
        }
    }
}
