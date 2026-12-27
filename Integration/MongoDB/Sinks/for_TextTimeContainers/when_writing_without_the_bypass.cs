// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_writing_without_the_bypass.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

[Collection(MongoDBCollection.Name)]
public class when_writing_without_the_bypass(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        public MongoWriteException Insert;
        public MongoWriteException Upsert;
        public MongoWriteException Update;
        public MongoWriteException UpdateMany;
        public MongoBulkWriteException<BsonDocument> Bulk;
        public IEnumerable<BsonDocument> Documents;

        async Task Establish()
        {
            await CreateTextContainer();
            await Container().UpdateOneAsync(WithId("existing"), SetAt("before"), HintAndBypass);
        }

        async Task Because()
        {
            var upsert = new UpdateOptions { IsUpsert = true };
            Insert = await Catch.Exception(() => Container().InsertOneAsync(new BsonDocument("_id", "inserted"))) as MongoWriteException;
            Upsert = await Catch.Exception(() => Container().UpdateOneAsync(WithId("upserted"), SetAt("after"), upsert)) as MongoWriteException;
            Update = await Catch.Exception(() => Container().UpdateOneAsync(WithId("existing"), SetAt("after"), upsert)) as MongoWriteException;
            UpdateMany = await Catch.Exception(() => Container().UpdateManyAsync(new BsonDocument("at", "before"), SetAt("after"))) as MongoWriteException;
            Bulk = await Catch.Exception(() => Container().BulkWriteAsync(
                [new UpdateOneModel<BsonDocument>(WithId("existing"), SetAt("after")) { IsUpsert = true }])) as MongoBulkWriteException<BsonDocument>;
            Documents = await DocumentsIn();
        }
    }

    [Fact] void should_refuse_an_insert() => Context.Insert.WriteError.Code.ShouldEqual(context.ValidationFailed);
    [Fact] void should_refuse_an_upsert_of_a_new_document() => Context.Upsert.WriteError.Code.ShouldEqual(context.ValidationFailed);
    [Fact] void should_refuse_an_update_of_an_existing_document() => Context.Update.WriteError.Code.ShouldEqual(context.ValidationFailed);
    [Fact] void should_refuse_an_update_of_many() => Context.UpdateMany.WriteError.Code.ShouldEqual(context.ValidationFailed);
    [Fact] void should_refuse_a_bulk_write() => Context.Bulk.WriteErrors[0].Code.ShouldEqual(context.ValidationFailed);
    [Fact] void should_leave_the_documents_as_they_were() => Context.Documents.ShouldContainOnly(new BsonDocument { { "_id", "existing" }, { "at", "before" } });
}
