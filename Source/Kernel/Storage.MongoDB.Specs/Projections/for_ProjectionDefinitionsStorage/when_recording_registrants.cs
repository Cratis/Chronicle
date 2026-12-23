// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_recording_registrants(MongoDBFixture fixture) : for_ProjectionDefinitionConverters.given.a_populated_definition
{
    [Fact]
    async Task should_keep_the_latest_registrant_across_saves_and_remove_it_with_the_definition()
    {
        var client = new MongoClient(fixture.ConnectionString);
        var database = client.GetDatabase(MongoDBSpecDatabaseNames.New());
        var eventStoreDatabase = Substitute.For<IEventStoreDatabase>();
        eventStoreDatabase.GetCollection<Projection>(Arg.Any<string?>()).Returns(call => database.GetCollection<Projection>(call.Arg<string?>()));
        eventStoreDatabase.GetCollection<ProjectionRegistrant>(Arg.Any<string?>()).Returns(call => database.GetCollection<ProjectionRegistrant>(call.Arg<string?>()));
        var storage = new ProjectionDefinitionsStorage(eventStoreDatabase);
        var other = (ProjectionId)"other";
        try
        {
            await storage.Save(_definition);
            (await storage.GetRegistrants()).ShouldBeEmpty();

            await storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "first", [other] = "another" });
            await storage.SetRegistrants(new Dictionary<ProjectionId, string> { [_definition.Identifier] = "second" });
            await storage.Save(_definition);
            var recorded = await storage.GetRegistrants();

            await storage.DeleteWithRegistrant(_definition.Identifier);
            var afterDelete = await storage.GetRegistrants();

            recorded[_definition.Identifier].ShouldEqual("second");
            recorded[other].ShouldEqual("another");
            afterDelete.Keys.ShouldContainOnly(other);
        }
        finally
        {
            await client.DropDatabaseAsync(database.DatabaseNamespace.DatabaseName);
        }
    }
}
