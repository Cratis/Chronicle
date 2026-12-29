// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Fencing.for_SinkBatchDocuments.when_requiring_a_retry_safe_update;

public class with_claim_operators : Specification
{
    [Theory]
    [InlineData("$addToSet")]
    [InlineData("$pullAll")]
    public void should_admit_only_the_claim_path(string operation)
    {
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.DocumentSerializer.Returns(BsonDocumentSerializer.Instance);
        collection.Settings.Returns(new MongoCollectionSettings());
        collection.CollectionNamespace.Returns(new CollectionNamespace("specs", "orders"));
        var value = new BsonArray { "claim" };
        var onlyClaims = new BsonDocument(operation, new BsonDocument("__claims", value));
        var mixed = new BsonDocument(operation, new BsonDocument { { "__claims", value }, { "other", value } });

        Catch.Exception(() => SinkBatchDocuments.RequireRetrySafe(collection, onlyClaims, 2)).ShouldBeNull();
        Catch.Exception(() => SinkBatchDocuments.RequireRetrySafe(collection, mixed, 2)).ShouldBeOfExactType<NonIdempotentWriteCannotBeSplit>();
    }
}
