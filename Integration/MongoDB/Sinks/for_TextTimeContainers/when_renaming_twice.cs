// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_renaming_twice.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

[Collection(MongoDBCollection.Name)]
public class when_renaming_twice(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        const string ShadowName = "things-replay";
        const string PromotingName = "things-promoting";

        public BsonValue StoredValidator;
        public IEnumerable<string> Indexes;
        public MongoWriteException OrdinaryInsert;
        public Exception TextUpsert;

        async Task Establish() => await CreateTextContainer(ShadowName);

        async Task Because()
        {
            await _database.RenameCollectionAsync(ShadowName, PromotingName);
            await _database.RenameCollectionAsync(PromotingName, ContainerName);
            StoredValidator = await ValidatorOf(ContainerName);
            Indexes = await IndexesOf(ContainerName);
            OrdinaryInsert = await Catch.Exception(() => Container().InsertOneAsync(new BsonDocument("_id", "ordinary"))) as MongoWriteException;
            TextUpsert = await Catch.Exception(() => Container().UpdateOneAsync(WithId("text"), SetAt("09:30:00.0000001"), HintAndBypass));
        }
    }

    [Fact] void should_keep_the_validator() => Context.StoredValidator.ShouldEqual(context.Validator);
    [Fact] void should_keep_the_reserved_index() => Context.Indexes.ShouldContain(context.IndexName);
    [Fact] void should_still_refuse_an_ordinary_insert() => Context.OrdinaryInsert.WriteError.Code.ShouldEqual(context.ValidationFailed);
    [Fact] void should_still_accept_a_text_write() => Context.TextUpsert.ShouldBeNull();
}
