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

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes;

public class and_a_child_is_added_beside_a_stored_protected_child : Specification
{
    const string Children = "children";
    const string ChildId = "childId";
    const string Name = "name";
    const string Parent = "parent";
    const string FirstChild = "first-child";
    const string SecondChild = "second-child";
    const string EncryptedName = "encrypted-name";
    const string DecryptedName = "decrypted-name";

    const string SchemaJson = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "children": { "type": "array", "items": { "type": "object", "properties": { "childId": { "type": "string" }, "name": { "type": "string" } } } }
          }
        }
        """;

    InMemorySink _sink;
    IDictionary<string, object?>[] _children;

    async Task Establish()
    {
        _sink = new InMemorySink(CreateReadModelDefinition(), new TypeFormats());
        var state = new ExpandoObject();
        Change[] changes =
        [
            new PropertiesChanged<ExpandoObject>(state, [
                new PropertyDifference(new PropertyPath(Children), null, new List<ExpandoObject> { Child(FirstChild, EncryptedName) })
            ])
        ];
        await _sink.ApplyChanges(new Key(Parent, ArrayIndexers.NoIndexers), Changeset(new ExpandoObject(), changes), 1UL);
    }

    async Task Because()
    {
        // The pipeline hands the sink a decrypted initial state, while the stored row holds the encrypted values.
        var initialState = new ExpandoObject();
        ((IDictionary<string, object?>)initialState)[Children] = new List<ExpandoObject> { Child(FirstChild, DecryptedName) };
        var childIndexer = new ArrayIndexers([new ArrayIndexer(new PropertyPath(Children), new PropertyPath(ChildId), SecondChild)]);
        Change[] changes =
        [
            new ChildAdded(Child(SecondChild, EncryptedName), new PropertyPath(Children), new PropertyPath(ChildId), SecondChild, childIndexer)
        ];
        await _sink.ApplyChanges(new Key(Parent, childIndexer), Changeset(initialState, changes), 2UL);
        var parent = (IDictionary<string, object?>)(await _sink.FindOrDefault(new Key(Parent, ArrayIndexers.NoIndexers)))!;
        _children = ((IEnumerable<object>)parent[Children]!).Cast<IDictionary<string, object?>>().ToArray();
    }

    void Destroy() => _sink.Dispose();

    [Fact] public void should_keep_the_stored_value_of_the_earlier_child() => _children[0][Name].ShouldEqual(EncryptedName);
    [Fact] public void should_add_the_new_child() => _children.Select(_ => _[ChildId]).ShouldEqual<IEnumerable<object?>>([FirstChild, SecondChild]);

    static ExpandoObject Child(string id, string name)
    {
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)[ChildId] = id;
        ((IDictionary<string, object?>)child)[Name] = name;
        return child;
    }

    static IChangeset<AppendedEvent, ExpandoObject> Changeset(ExpandoObject initialState, Change[] changes)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(initialState);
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
}
