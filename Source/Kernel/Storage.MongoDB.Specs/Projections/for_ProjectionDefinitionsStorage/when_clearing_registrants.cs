// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_clearing_registrants(MongoDBFixture fixture) : for_ProjectionDefinitionConverters.given.a_populated_definition
{
    [Fact]
    async Task should_remove_all_claims_and_keep_the_definition()
    {
        var client = new MongoClient(fixture.ConnectionString);
        var database = client.GetDatabase(MongoDBSpecDatabaseNames.New());
        var eventStoreDatabase = Substitute.For<IEventStoreDatabase>();
        eventStoreDatabase.GetCollection<Projection>(Arg.Any<string?>()).Returns(call => database.GetCollection<Projection>(call.Arg<string?>()));
        eventStoreDatabase.GetCollection<ProjectionRegistrant>(Arg.Any<string?>()).Returns(call => database.GetCollection<ProjectionRegistrant>(call.Arg<string?>()));
        var storage = new ProjectionDefinitionsStorage(eventStoreDatabase);
        try
        {
            await storage.Save(_definition);
            await storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "app", [(ProjectionId)"stale"] = "another-app" });

            await storage.ClearRegistrants();

            (await storage.GetRegistrants()).ShouldBeEmpty();
            (await storage.GetAll()).Select(definition => (definition.Identifier, definition.ReadModel))
                .ShouldContainOnly((_definition.Identifier, _definition.ReadModel));
        }
        finally
        {
            await client.DropDatabaseAsync(database.DatabaseNamespace.DatabaseName);
        }
    }
}
