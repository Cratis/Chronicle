// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Security;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.when_reading;

[Collection(MongoDBCollection.Name)]
public class an_application_with_legacy_properties(MongoDBFixture fixture) : an_existing_application(fixture)
{
    Application? _application;

    Task Establish() => _documents.UpdateOneAsync(
        FilterDefinition<BsonDocument>.Empty,
        Builders<BsonDocument>.Update.Set("properties", new BsonDocument("settings", new BsonDocument())));

    async Task Because() => _application = await _storage.GetById(_original.Id);

    [Fact] void should_read_the_old_value_as_an_empty_object() =>
        JsonElement.DeepEquals(_application!.Properties["settings"], JsonSerializer.Deserialize<JsonElement>("{}")).ShouldBeTrue();
}
