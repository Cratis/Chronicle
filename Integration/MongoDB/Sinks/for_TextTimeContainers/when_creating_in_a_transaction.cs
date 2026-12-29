// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using context = Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers.when_creating_in_a_transaction.context;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_TextTimeContainers;

[Collection(MongoDBCollection.Name)]
public class when_creating_in_a_transaction(context context) : MongoDBGiven<context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : for_TextTimeContainers.given.a_text_container(fixture)
    {
        public BsonValue StoredValidator;
        public IEnumerable<string> Indexes;

        async Task Because()
        {
            await CreateTextContainer();
            StoredValidator = await ValidatorOf(ContainerName);
            Indexes = await IndexesOf(ContainerName);
        }
    }

    [Fact] void should_keep_the_validator() => Context.StoredValidator.ShouldEqual(context.Validator);
    [Fact] void should_have_the_reserved_index() => Context.Indexes.ShouldContain(context.IndexName);
}
