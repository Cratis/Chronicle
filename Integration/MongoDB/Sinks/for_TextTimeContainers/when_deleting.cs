// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_deleting.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

[Collection(MongoDBCollection.Name)]
public class when_deleting(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        const string DateContainer = "dates";

        public Exception SingleInDates;
        public Exception BulkInDates;
        public Exception SingleInMissing;
        public IEnumerable<BsonDocument> Documents;
        public IEnumerable<BsonDocument> DocumentsInDates;

        async Task Establish()
        {
            await CreateTextContainer();
            foreach (var container in new[] { ContainerName, DateContainer })
            {
                await Container(container).InsertManyAsync(
                    [new BsonDocument("_id", "single"), new BsonDocument("_id", "bulk")],
                    new InsertManyOptions { BypassDocumentValidation = true });
            }
        }

        async Task Because()
        {
            await DeleteSingle(ContainerName);
            await DeleteInBulk(ContainerName);
            Documents = await DocumentsIn();

            SingleInDates = await Catch.Exception(() => DeleteSingle(DateContainer));
            BulkInDates = await Catch.Exception(() => DeleteInBulk(DateContainer));
            DocumentsInDates = await DocumentsIn(DateContainer);

            SingleInMissing = await Catch.Exception(() => DeleteSingle("missing"));
        }

        Task DeleteSingle(string container) => new TextTimeSinkWrites().DeleteOne(Container(container), WithId("single"));

        Task DeleteInBulk(string container) =>
            new TextTimeSinkWrites().BulkWrite(Container(container), [new DeleteOneModel<BsonDocument>(WithId("bulk"))], CancellationToken.None);
    }

    [Fact] void should_delete_in_a_container_that_holds_text() => Context.Documents.ShouldBeEmpty();
    [Fact] void should_refuse_a_single_delete_in_a_container_that_holds_dates() => TimeFormatRefusal.IsMissingHint(Context.SingleInDates).ShouldBeTrue();
    [Fact] void should_refuse_a_bulk_delete_in_a_container_that_holds_dates() => TimeFormatRefusal.IsMissingHint(Context.BulkInDates).ShouldBeTrue();
    [Fact] void should_not_refuse_a_delete_in_a_container_that_does_not_exist() => Context.SingleInMissing.ShouldBeNull();
    [Fact] void should_keep_the_documents_there() => Context.DocumentsInDates.Count().ShouldEqual(2);
}
