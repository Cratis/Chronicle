// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Security;
using MongoDB.Driver;
using ApplicationId = Cratis.Chronicle.Concepts.Security.ApplicationId;

namespace Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.given;

public class an_existing_application(MongoDBFixture fixture) : Specification
{
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    MongoClient _client;
    protected ApplicationStorage _storage;
    protected Application _original;

    async Task Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        var collection = _client.GetDatabase(_databaseName).GetCollection<Application>(WellKnownCollectionNames.Applications);
        var database = Substitute.For<IDatabase>();
        database.GetCollection<Application>(WellKnownCollectionNames.Applications).Returns(collection);
        _storage = new ApplicationStorage(database);
        _original = ApplicationFromAddedEvent(Guid.NewGuid(), "spec-client");
        await _storage.Create(_original);
    }

    async Task Destroy()
    {
        await _client.DropDatabaseAsync(_databaseName);
        _client.Dispose();
    }

    protected static Application ApplicationFromAddedEvent(ApplicationId id, ClientId clientId) => new()
    {
        Id = id,
        ClientId = clientId,
        ClientSecret = "test-hash",
        Type = "confidential",
        ConsentType = "implicit",
        Permissions = ["ept:token", "gt:client_credentials", "gt:password", "gt:refresh_token"],
        Properties = ImmutableDictionary<PropertyName, JsonElement>.Empty.Add("settings", JsonSerializer.Deserialize<JsonElement>("""{"enabled":true}""")),
    };

    protected async Task AssertOnlyOriginalApplicationRemains()
    {
        var application = (await _storage.GetAll()).Single();
        application.Id.ShouldEqual(_original.Id);
        application.ClientId.ShouldEqual(_original.ClientId);
        (application.ClientSecret == _original.ClientSecret).ShouldBeTrue();
        application.Type.ShouldEqual(_original.Type);
        application.ConsentType.ShouldEqual(_original.ConsentType);
        application.Permissions.SequenceEqual(_original.Permissions).ShouldBeTrue();
        application.Properties.Keys.Single().ShouldEqual(_original.Properties.Keys.Single());
    }
}
