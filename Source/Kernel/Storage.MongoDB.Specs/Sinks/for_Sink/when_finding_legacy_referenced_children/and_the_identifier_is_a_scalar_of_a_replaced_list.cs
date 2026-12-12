// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using Given = Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children;

/// <summary>
/// A child keyed by a single Guid, stored as text before referenced collections were typed, is still removed, updated and found.
/// </summary>
/// <param name="fixture">The MongoDB fixture.</param>
[Collection(MongoDBCollection.Name)]
public class and_the_identifier_is_a_scalar_of_a_replaced_list(MongoDBFixture fixture) : Given.a_sink_with_referenced_scalar_keyed_children<MongoSinkHarness>
{
    const string Legacy = "legacy";
    const string Updated = "updated";

    static readonly Guid _legacyTarget = new("00000000-0000-0000-0000-0000000000b1");
    static readonly Guid _legacySibling = new("00000000-0000-0000-0000-0000000000b2");

    string[] _afterUpdate;
    string[] _afterRemoval;
    object? _found;

    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };

    async Task Establish() => await _harness.Database.GetCollection<BsonDocument>("parents").InsertOneAsync(new BsonDocument
    {
        ["_id"] = Legacy,
        ["lastUpdated"] = "initial",
        ["items"] = new BsonArray
        {
            new BsonDocument { ["id"] = _legacyTarget.ToString(), ["name"] = Target },
            new BsonDocument { ["id"] = _legacySibling.ToString(), ["name"] = Sibling }
        }
    });

    async Task Because()
    {
        var target = _legacyTarget.ToString();
        var indexers = new ArrayIndexers([new ArrayIndexer(Items, Identifier, target)]);
        var found = await _sink.TryFindRootKeyByChildValue("[items].id", target);
        _found = found.TryGetValue(out var key) ? key.Value : null;

        await ApplyTo(new Key(Legacy, indexers), new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("[items].name", Target, Updated, indexers)]));
        _afterUpdate = await NamesOf();
        await ApplyTo(new Key(Legacy, indexers), new ChildRemoved(new ExpandoObject(), Items, Identifier, target));
        _afterRemoval = await NamesOf();
    }

    [Fact] void should_find_the_root_of_the_child() => _found.ShouldEqual(Legacy);
    [Fact] void should_update_the_child() => _afterUpdate.ShouldEqual<IEnumerable<string>>([Updated, Sibling]);
    [Fact] void should_remove_the_child() => _afterRemoval.ShouldEqual<IEnumerable<string>>([Sibling]);

    async Task ApplyTo(Key key, Change change)
    {
        var state = (await _sink.FindOrDefault(new Key(Legacy, ArrayIndexers.NoIndexers)))!;
        var changeset = NSubstitute.Substitute.For<Cratis.Chronicle.Changes.IChangeset<Cratis.Chronicle.Concepts.Events.AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(state);
        changeset.Changes.Returns([change]);
        await _sink.ApplyChanges(key, changeset, 20UL);
    }

    async Task<string[]> NamesOf()
    {
        var state = (await _sink.FindOrDefault(new Key(Legacy, ArrayIndexers.NoIndexers)))!;
        return ((IEnumerable<object>)((IDictionary<string, object?>)state)["items"]!)
            .Cast<IDictionary<string, object?>>()
            .Select(item => (string)item["name"]!)
            .ToArray();
    }
}
