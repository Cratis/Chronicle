// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim.given;

public abstract class a_mongo_claim(MongoDBFixture fixture) : a_claimed_counter<MongoSinkHarness>
{
    protected MongoSinkHarness _harness;

    protected IMongoCollection<BsonDocument> Rows => _harness.Database.GetCollection<BsonDocument>(ContainerName);

    protected static IChangeset<AppendedEvent, ExpandoObject> Changes(params Change[] changes)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.InitialState.Returns(new ExpandoObject());
        changeset.Changes.Returns(changes);
        changeset.HasJoined().Returns(changes.Any(change => change is Joined));
        changeset.HasBeenRemoved().Returns(changes.Any(change => change is Removed));
        return changeset;
    }

    protected override MongoSinkHarness CreateHarness() => _harness = new() { Fixture = fixture };
}
