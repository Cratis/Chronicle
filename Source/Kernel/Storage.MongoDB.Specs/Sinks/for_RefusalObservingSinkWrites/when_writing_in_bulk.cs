// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_RefusalObservingSinkWrites;

public class when_writing_in_bulk : Specification
{
    RefusalObservingSinkWrites _writes;
    ISinkWrites _inner;
    IMongoCollection<BsonDocument> _collection;
    WriteModel<BsonDocument>[] _requests;
    HashSet<WriteModel<BsonDocument>> _guarded;

    void Establish()
    {
        _collection = Substitute.For<IMongoCollection<BsonDocument>>();
        _requests = [new DeleteOneModel<BsonDocument>(new BsonDocument("_id", "one"))];
        _guarded = [];
        _inner = Substitute.For<ISinkWrites>();
        _writes = new(_inner, _ => { });
    }

    async Task Because()
    {
        await _writes.BulkWrite(_collection, _requests, CancellationToken.None);
        await _writes.BulkWrite(_collection, _requests, _guarded, CancellationToken.None);
    }

    [Fact] void should_forward_the_plain_bulk_write() => _inner.Received(1).BulkWrite(_collection, _requests, CancellationToken.None);
    [Fact] void should_forward_the_guarded_upserts() => _inner.Received(1).BulkWrite(_collection, _requests, _guarded, CancellationToken.None);
}
