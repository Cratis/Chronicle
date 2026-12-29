// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_upserting_with_the_hint.and_the_container_is_missing.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_upserting_with_the_hint;

[Collection(MongoDBCollection.Name)]
public class and_the_container_is_missing(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        const string BulkContainerName = "things-in-bulk";

        public Exception Single;
        public Exception Bulk;
        public IEnumerable<BsonDocument> Documents;
        public IEnumerable<BsonDocument> BulkDocuments;

        async Task Because()
        {
            Single = await Catch.Exception(() => Container().UpdateOneAsync(WithId("new"), SetAt("after"), HintAndBypass));
            Bulk = await Catch.Exception(() => UpsertInBulk(BulkContainerName, "new"));
            Documents = await DocumentsIn();
            BulkDocuments = await DocumentsIn(BulkContainerName);
        }
    }

    [Fact] void should_refuse_a_single_write() => Context.Single.Message.ShouldContain("hint");
    [Fact] void should_refuse_a_bulk_write() => Context.Bulk.Message.ShouldContain("hint");
    [Fact] void should_not_store_the_single_document() => Context.Documents.ShouldBeEmpty();
    [Fact] void should_not_store_the_bulk_document() => Context.BulkDocuments.ShouldBeEmpty();
}
