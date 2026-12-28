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

namespace Cratis.Chronicle.Storage.InMemory.Sinks.for_InMemorySink.when_applying_changes;

public class and_a_child_is_removed_beside_a_stored_protected_child : Specification
{
    const string Children = "children";
    const string ChildId = "childId";
    const string Name = "name";
    const string RemovedChild = "removed-child";
    const string KeptChild = "kept-child";
    const string EncryptedName = "encrypted-name";
    const string DecryptedName = "decrypted-name";

    readonly Key _key = new("parent", ArrayIndexers.NoIndexers);
    InMemorySink _sink;
    IDictionary<string, object?>[] _children;

    async Task Establish()
    {
        _sink = new InMemorySink(CreateReadModelDefinition(), new TypeFormats());
        var children = new List<ExpandoObject> { Child(RemovedChild, EncryptedName), Child(KeptChild, EncryptedName) };
        var change = new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference(new PropertyPath(Children), null, children)]);
        await _sink.ApplyChanges(_key, Changeset(new ExpandoObject(), change), 1UL);
    }

    async Task Because()
    {
        var initialState = new ExpandoObject();
        var removedChild = Child(RemovedChild, DecryptedName);
        ((IDictionary<string, object?>)initialState)[Children] = new List<ExpandoObject> { removedChild, Child(KeptChild, DecryptedName) };
        var change = new ChildRemoved(removedChild, new PropertyPath(Children), new PropertyPath(ChildId), RemovedChild);
        await _sink.ApplyChanges(_key, Changeset(initialState, change), 2UL);

        var parent = (IDictionary<string, object?>)(await _sink.FindOrDefault(_key))!;
        _children = ((IEnumerable<object>)parent[Children]!).Cast<IDictionary<string, object?>>().ToArray();
    }

    void Destroy() => _sink.Dispose();

    [Fact] void should_remove_the_child() => _children.Select(_ => _[ChildId]).ShouldEqual<IEnumerable<object?>>([KeptChild]);
    [Fact] void should_preserve_the_encrypted_value_of_the_remaining_child() => _children[0][Name].ShouldEqual(EncryptedName);

    static ExpandoObject Child(string id, string name)
    {
        var child = new ExpandoObject();
        ((IDictionary<string, object?>)child)[ChildId] = id;
        ((IDictionary<string, object?>)child)[Name] = name;
        return child;
    }

    static IChangeset<AppendedEvent, ExpandoObject> Changeset(ExpandoObject initialState, Change change)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(initialState);
        changeset.Changes.Returns([change]);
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
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
            []);
}
