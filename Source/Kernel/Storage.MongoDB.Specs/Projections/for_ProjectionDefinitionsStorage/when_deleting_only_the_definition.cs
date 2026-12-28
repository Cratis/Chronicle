// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_deleting_only_the_definition(MongoDBFixture fixture) : for_ProjectionDefinitionConverters.given.a_populated_definition
{
    [Fact]
    async Task should_remove_the_definition_without_accessing_claims()
    {
        var client = new MongoClient(fixture.ConnectionString);
        var database = client.GetDatabase(MongoDBSpecDatabaseNames.New());
        var eventStoreDatabase = Substitute.For<IEventStoreDatabase>();
        eventStoreDatabase.GetCollection<Projection>(Arg.Any<string?>()).Returns(call => database.GetCollection<Projection>(call.Arg<string?>()));
        var storage = new ProjectionDefinitionsStorage(eventStoreDatabase);
        try
        {
            await storage.Save(_definition);

            await storage.Delete(_definition.Identifier);

            (await storage.Has(_definition.Identifier)).ShouldBeFalse();
            eventStoreDatabase.DidNotReceive().GetCollection<ProjectionRegistrant>(Arg.Any<string?>());
        }
        finally
        {
            await client.DropDatabaseAsync(database.DatabaseNamespace.DatabaseName);
        }
    }
}
