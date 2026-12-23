// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_position_from_an_earlier_release_is_named_after_the_collection(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    int _count;

    async Task Because()
    {
        await Increment("issue-1", 10);
        await Ledger.DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);

        // The earlier release named rows after the read model, whose identifier can be any text, including this collection's UUID.
        var readModel = (await UuidOf(Container))!.AsBsonBinaryData.ToGuid(GuidRepresentation.Standard).ToString();
        await Ledger.InsertOneAsync(new BsonDocument { { "_id", $"{readModel}/{KeyOf("issue-1")}" }, { "rm", readModel }, { "s", 20L } });

        await Increment("issue-1", 11);
        _count = await StoredCount();
    }

    [Fact] void should_apply_the_event() => _count.ShouldEqual(2);
}
