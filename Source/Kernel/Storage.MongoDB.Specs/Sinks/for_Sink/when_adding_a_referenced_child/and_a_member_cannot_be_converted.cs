// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using MongoDB.Bson;
using MongoDB.Driver;
using Given = Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_adding_a_referenced_child;

/// <summary>
/// A child whose member its schema cannot represent was stored untyped before referenced collections were typed, and still is, rather than failing the write.
/// </summary>
/// <param name="fixture">The MongoDB fixture.</param>
[Collection(MongoDBCollection.Name)]
public class and_a_member_cannot_be_converted(MongoDBFixture fixture) : Given.a_sink_with_referenced_composite_keyed_children<MongoSinkHarness>
{
    const string Odd = "odd";

    Exception _error;
    string[] _names;

    protected override MongoSinkHarness CreateHarness() => new() { Fixture = fixture };

    async Task Because()
    {
        var key = KeyParts(("id", "z"), ("tenant", "not-a-guid"));
        _error = await Catch.Exception(async () => await Apply(new Key(First, Indexers(key)), new ChildAdded(Child(Odd, key), Children, Identifier, key, Indexers(key))));
        var parents = _harness.Database.GetCollection<BsonDocument>("parents");
        var parent = await parents.Find(new BsonDocument("_id", First)).FirstAsync();
        _names = parent["children"].AsBsonArray.Select(child => child.AsBsonDocument["name"].AsString).ToArray();
    }

    [Fact] void should_not_fail_the_write() => _error.ShouldBeNull();
    [Fact] void should_store_the_child() => _names.ShouldContain(Odd);
}
