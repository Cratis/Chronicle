// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_releasing_a_database_with_handed_out_collections;

public class and_the_collection_was_derived_before_release : mongodb_storage_connections
{
    IMongoCollection<BsonDocument> _collection;
    IMongoCollection<BsonDocument> _withWriteConcern;
    IMongoCollection<BsonDocument> _fromCollectionDatabase;
    IMongoCollection<BsonDocument> _fromDerivedDatabase;
    Exception _withWriteConcernError;
    Exception _fromCollectionDatabaseError;
    Exception _fromDerivedDatabaseError;
    Exception _indexesError;

    void Establish()
    {
        var database = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme");
        _collection = database.GetCollection<BsonDocument>("events");
        _withWriteConcern = _collection.WithWriteConcern(WriteConcern.WMajority);
        _fromCollectionDatabase = _collection.Database.GetCollection<BsonDocument>("other");
        _fromDerivedDatabase = database.WithReadPreference(ReadPreference.SecondaryPreferred).GetCollection<BsonDocument>("events");
        _connections.Release(database);
    }

    async Task Because()
    {
        var document = new BsonDocument("_id", 1);
        _withWriteConcernError = await Catch.Exception(() => _withWriteConcern.InsertOneAsync(document));
        _fromCollectionDatabaseError = await Catch.Exception(() => _fromCollectionDatabase.InsertOneAsync(document));
        _fromDerivedDatabaseError = await Catch.Exception(() => _fromDerivedDatabase.InsertOneAsync(document));
        _indexesError = Catch.Exception(() => _ = _collection.Indexes);
    }

    [Fact] void should_refuse_the_write_through_the_collection_with_another_write_concern() => _withWriteConcernError.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_refuse_the_write_through_the_collection_obtained_via_its_database() => _fromCollectionDatabaseError.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_refuse_the_write_through_the_collection_on_the_database_with_another_read_preference() => _fromDerivedDatabaseError.ShouldBeOfExactType<ObjectDisposedException>();
    [Fact] void should_refuse_access_to_indexes() => _indexesError.ShouldBeOfExactType<ObjectDisposedException>();
}
