// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using Given = Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_finding_legacy_referenced_children.given;

/// <summary>
/// A sink over a referenced collection that also holds children stored the way they were before referenced collections
/// were typed. Two shapes existed: a child added one by one (identifier renamed to _id, values as given) and a list
/// replaced as a whole (nothing renamed, values as given). Guids arrived as text in both.
/// </summary>
/// <param name="fixture">The MongoDB fixture.</param>
[Collection(MongoDBCollection.Name)]
public abstract class a_sink_with_legacy_referenced_children(MongoDBFixture fixture) : Given.a_sink_with_referenced_composite_keyed_children<MongoSinkHarness>
{
    protected const string Added = "legacy-added";
    protected const string Replaced = "legacy-replaced";

    protected static readonly Guid Legacy = new("00000000-0000-0000-0000-0000000000a1");
    protected static readonly Guid LegacySibling = new("00000000-0000-0000-0000-0000000000a2");
    protected static readonly Guid LegacyReplaced = new("00000000-0000-0000-0000-0000000000a3");
    protected static readonly Guid LegacyReplacedSibling = new("00000000-0000-0000-0000-0000000000a4");

    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };

    protected static BsonDocument AddedChild(string name, Guid tenant) => new()
    {
        ["key"] = new BsonDocument { ["_id"] = "a", ["tenant"] = tenant.ToString() },
        ["name"] = name
    };

    protected static BsonDocument ReplacedChild(string name, Guid tenant) => new()
    {
        ["key"] = new BsonDocument { ["id"] = "a", ["tenant"] = tenant.ToString() },
        ["name"] = name
    };

    async Task Establish()
    {
        var parents = _harness.Database.GetCollection<BsonDocument>("parents");
        await parents.InsertManyAsync(
        [
            Parent(Added, AddedChild(Target, Legacy), AddedChild(Sibling, LegacySibling)),
            Parent(Replaced, ReplacedChild(Target, LegacyReplaced), ReplacedChild(Sibling, LegacyReplacedSibling))
        ]);
    }

    static BsonDocument Parent(string id, params BsonDocument[] children) => new()
    {
        ["_id"] = id,
        ["lastUpdated"] = "initial",
        ["children"] = new BsonArray(children)
    };
}
