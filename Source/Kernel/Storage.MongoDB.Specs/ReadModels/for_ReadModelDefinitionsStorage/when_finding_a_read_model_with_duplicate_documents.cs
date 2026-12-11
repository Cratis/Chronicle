// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Projections;
using Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_finding_a_read_model_with_duplicate_documents(MongoDBFixture fixture) : a_read_model_definitions_storage(fixture)
{
    Exception _exception;

    async Task Establish()
    {
        const string sourceCollection = "definition-source";
        var source = CreateStorage(sourceCollection);
        await source.Save(Definition("first"));
        await source.Save(Definition("second"));

        // A collection enforces unique _id values; a view can present both documents with the same _id.
        await _database.CreateViewAsync<ReadModel, ReadModel>(
            WellKnownCollectionNames.ReadModelDefinitions,
            sourceCollection,
            new BsonDocument[] { new("$set", new BsonDocument("_id", "orders")) });
    }

    async Task Because() => _exception = await Catch.Exception(() => _storage.FindOrDefault("orders"));

    [Fact] void should_throw_for_the_duplicate_identifier() => _exception.ShouldBeOfExactType<InvalidOperationException>();
}
