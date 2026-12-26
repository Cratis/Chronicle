// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_upserting_with_the_hint.and_the_container_has_no_such_index.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_upserting_with_the_hint;

[Collection(MongoDBCollection.Name)]
public class and_the_container_has_no_such_index(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        public Exception NewDocument;
        public Exception ExistingDocument;
        public Exception Bulk;
        public IEnumerable<BsonDocument> Documents;

        async Task Establish() => await Container().InsertOneAsync(new BsonDocument { { "_id", "existing" }, { "at", "before" } });

        async Task Because()
        {
            NewDocument = await Catch.Exception(() => Container().UpdateOneAsync(WithId("new"), SetAt("after"), HintAndBypass));
            ExistingDocument = await Catch.Exception(() => Container().UpdateOneAsync(WithId("existing"), SetAt("after"), HintAndBypass));
            Bulk = await Catch.Exception(() => UpsertInBulk(ContainerName, "existing"));
            Documents = await DocumentsIn();
        }
    }

    [Fact] void should_refuse_a_new_document() => Context.NewDocument.Message.ShouldContain("hint");
    [Fact] void should_refuse_an_existing_document() => Context.ExistingDocument.Message.ShouldContain("hint");
    [Fact] void should_refuse_a_bulk_write() => Context.Bulk.Message.ShouldContain("hint");
    [Fact] void should_leave_the_documents_as_they_were() => Context.Documents.ShouldContainOnly(new BsonDocument { { "_id", "existing" }, { "at", "before" } });
}
