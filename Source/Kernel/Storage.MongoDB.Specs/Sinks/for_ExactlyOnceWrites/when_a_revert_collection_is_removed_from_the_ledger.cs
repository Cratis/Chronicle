// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_revert_collection_is_removed_from_the_ledger(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    List<BsonValue> _remaining = [];
    BsonValue? _primary;
    BsonValue? _other;

    async Task Because()
    {
        const string revert = "reverted";
        await Increment("issue-1", 5);
        await _otherDatabase.CreateCollectionAsync(revert);
        await _otherDatabase.CreateCollectionAsync("other");
        _primary = await UuidOf(Container);
        _other = await UuidOf("other");
        var dropped = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.Standard);
        await Ledger.InsertManyAsync(new[] { await UuidOf(revert), _other, dropped }.Select(collection => new BsonDocument
        {
            { "_id", Guid.NewGuid().ToString() },
            { "c", collection },
            { "rm", _readModel.Identifier.Value },
            { "s", 1L }
        }));

        await _sink.Remove(revert);
        _remaining = (await Ledger.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync()).ConvertAll(row => row["c"]);
    }

    [Fact] void should_keep_only_the_positions_of_collections_that_remain() => _remaining.ShouldContainOnly(_primary!, _other!);
}
