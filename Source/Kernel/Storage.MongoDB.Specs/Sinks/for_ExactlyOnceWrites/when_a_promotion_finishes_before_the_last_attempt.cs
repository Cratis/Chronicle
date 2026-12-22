// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_a_promotion_finishes_before_the_last_attempt(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    int _lookups;
    BsonValue? _primary;
    BsonValue? _positionCollection;

    async Task Because()
    {
        await Increment("issue-1", 5);
        var promoting = $"replay-{Container}-promoting";
        await _otherDatabase.RenameCollectionAsync(Container, promoting);
        Interrupt(
            command => command.CommandName == "listCollections" && ++_lookups == 2,
            () => _otherDatabase.RenameCollection(promoting, Container));

        await Apply(CounterId, 10);
        _primary = await UuidOf(Container);
        _positionCollection = await CollectionOfPosition(10);
    }

    [Fact] void should_write_the_promoted_collection() => _positionCollection.ShouldEqual(_primary);
}
