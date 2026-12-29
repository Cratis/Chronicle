// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_inserting_a_document_with_the_marker.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

/// <summary>
/// Pins that the validator refuses every document, also one that holds the property the validator names.
/// </summary>
/// <param name="context">The context.</param>
[Collection(MongoDBCollection.Name)]
public class when_inserting_a_document_with_the_marker(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        public MongoWriteException Refusal;
        public IEnumerable<BsonDocument> Documents;

        async Task Establish() => await TextTimeContainer.Create(_database, ContainerName);

        async Task Because()
        {
            Refusal = await Catch.Exception(() => Container().InsertOneAsync(new BsonDocument { { "_id", "marked" }, { "__cratis_times_of_day", "text" } })) as MongoWriteException;
            Documents = await DocumentsIn();
        }
    }

    [Fact] void should_be_refused() => Context.Refusal.WriteError.Code.ShouldEqual(context.ValidationFailed);
    [Fact] void should_not_store_the_document() => Context.Documents.ShouldBeEmpty();
}
