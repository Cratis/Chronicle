// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_clearing_stops_before_the_documents_are_deleted(ReplicaSetMongoDBFixture fixture) : given.a_counter_written_by_several_partitions(fixture)
{
    Exception? _error;
    long _ledgerRows;

    async Task Because()
    {
        await Increment("issue-1", 10);
        var writes = Substitute.For<ISinkWrites>();
        writes
            .When(_ => _.DeleteMany(Arg.Any<IMongoCollection<BsonDocument>>(), Arg.Any<FilterDefinition<BsonDocument>>()))
            .Do(_ => throw new DocumentsCouldNotBeDeleted());

        _error = await Catch.Exception(() => new SinkCollections(_readModel, _database, null, writes).PrepareInitialRun());
        _ledgerRows = await LedgerRows();
    }

    [Fact] void should_fail() => _error.ShouldBeOfExactType<DocumentsCouldNotBeDeleted>();
    [Fact] void should_have_forgotten_what_was_applied_first() => _ledgerRows.ShouldEqual(0);

    sealed class DocumentsCouldNotBeDeleted : Exception;
}
