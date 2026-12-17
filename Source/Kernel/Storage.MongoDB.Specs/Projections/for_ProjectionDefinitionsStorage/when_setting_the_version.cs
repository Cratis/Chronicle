// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Projections.for_ProjectionDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_setting_the_version(MongoDBFixture fixture) : for_ProjectionDefinitionConverters.given.a_populated_definition
{
    [Fact]
    async Task should_only_change_the_version_and_allow_an_idempotent_retry()
    {
        var definition = _definition with { InitialModelState = new JsonObject { ["count"] = 42 }, Tags = ["one", "two"] };
        var client = new MongoClient(fixture.ConnectionString);
        var database = client.GetDatabase(MongoDBSpecDatabaseNames.New());
        var eventStoreDatabase = Substitute.For<IEventStoreDatabase>();
        eventStoreDatabase.GetCollection<Projection>(Arg.Any<string?>()).Returns(call => database.GetCollection<Projection>(call.Arg<string?>()));
        var storage = new ProjectionDefinitionsStorage(eventStoreDatabase);
        try
        {
            await storage.Save(definition);

            (await storage.TrySetVersion((ProjectionId)"missing", null, null)).ShouldBeFalse();
            (await storage.TrySetVersion(definition.Identifier, null, "1.0.0")).ShouldBeTrue();
            (await storage.TrySetVersion(definition.Identifier, null, "1.0.0")).ShouldBeTrue();
            (await storage.TrySetVersion(definition.Identifier, null, "0.9.0")).ShouldBeFalse();

            var restored = await storage.Get(definition.Identifier);
            restored.Version.ShouldEqual("1.0.0");
            restored.InitialModelState.ToJsonString().ShouldEqual(definition.InitialModelState.ToJsonString());
            restored.From.Keys.ShouldContainOnly(definition.From.Keys.ToArray());
            restored.Children.Keys.ShouldContainOnly(definition.Children.Keys.ToArray());
            restored.Tags.ShouldContainOnly(definition.Tags!.ToArray());
        }
        finally
        {
            await client.DropDatabaseAsync(database.DatabaseNamespace.DatabaseName);
        }
    }
}
