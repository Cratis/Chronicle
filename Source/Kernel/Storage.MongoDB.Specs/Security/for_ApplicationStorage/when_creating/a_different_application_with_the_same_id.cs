// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Security.for_ApplicationStorage.when_creating;

[Collection(MongoDBCollection.Name)]
public class a_different_application_with_the_same_id(MongoDBFixture fixture) : an_existing_application(fixture)
{
    [Theory]
    [InlineData("client ID")]
    [InlineData("client secret")]
    [InlineData("permissions")]
    [InlineData("property value")]
    async Task should_reject_the_conflict_and_keep_the_original(string field)
    {
        var incoming = field switch
        {
            "client ID" => _original with { ClientId = "other-client" },
            "client secret" => _original with { ClientSecret = Guid.NewGuid().ToString() },
            "permissions" => _original with { Permissions = ["ept:token"] },
            _ => _original with { Properties = _original.Properties.SetItem("settings", JsonSerializer.Deserialize<JsonElement>("""{"enabled":false,"label":"example"}""")) },
        };

        var error = await Catch.Exception(() => _storage.Create(incoming));

        error.ShouldBeOfExactType<MongoWriteException>();
        await AssertOnlyOriginalApplicationRemains();
    }
}
