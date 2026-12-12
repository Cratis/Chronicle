// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using MongoDB.Bson;
using MongoDB.Driver;
using Given = Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_storing_inline_children;

/// <summary>
/// Pins the stored shape of children of an inline collection, byte for byte, whether each was added or the whole list
/// was replaced. Resolving referenced collections must not move it.
/// </summary>
/// <param name="fixture">The MongoDB fixture.</param>
[Collection(MongoDBCollection.Name)]
public class and_reading_the_raw_document(MongoDBFixture fixture) : Given.a_sink_with_composite_keyed_children<MongoSinkHarness>
{
    BsonArray _afterAdding;
    BsonArray _afterReplacing;

    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };

    async Task Because()
    {
        _afterAdding = await RawChildren();
        var replaced = new List<ExpandoObject>
        {
            Child(Target, KeyParts(("id", "a"), ("tenant", G1))),
            Child(Sibling, KeyParts(("id", "a"), ("tenant", G3)))
        };
        await Apply(Root(First), new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("children", null, replaced)]));
        _afterReplacing = await RawChildren();
    }

    [Fact]
    void should_store_added_children_with_renamed_identifiers_and_typed_values() => Wrapped(_afterAdding).ShouldEqual(Wrapped(Stored(G1, G2)));

    [Fact]
    void should_store_a_replaced_list_in_the_same_shape() => Wrapped(_afterReplacing).ShouldEqual(Wrapped(Stored(G1, G3)));

    static byte[] Wrapped(BsonArray children) => new BsonDocument("children", children).ToBson();

    static BsonArray Stored(Guid targetTenant, Guid siblingTenant) => new()
    {
        Document(Target, targetTenant),
        Document(Sibling, siblingTenant)
    };

    static BsonDocument Document(string name, Guid tenant) => new()
    {
        ["key"] = new BsonDocument { ["_id"] = "a", ["tenant"] = new BsonBinaryData(tenant, GuidRepresentation.Standard) },
        ["name"] = name
    };

    async Task<BsonArray> RawChildren()
    {
        var parent = await _harness.Database.GetCollection<BsonDocument>("parents").Find(new BsonDocument("_id", First)).SingleAsync();
        return parent["children"].AsBsonArray;
    }
}
