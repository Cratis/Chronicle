// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Storage.InMemory.Security.for_ApplicationStorage.given;

public class an_existing_application : Specification
{
    protected ApplicationStorage _storage;
    protected Application _original;

    async Task Establish()
    {
        _storage = new ApplicationStorage();
        _original = new Application
        {
            Id = Guid.NewGuid(),
            ClientId = "spec-client",
            Permissions = ["ept:token"],
            Properties = Settings("""{"enabled":true,"level":1}"""),
        };
        await _storage.Create(_original);
    }

    void Destroy() => _storage.Dispose();

    protected static ImmutableDictionary<PropertyName, JsonElement> Settings(string json) =>
        ImmutableDictionary<PropertyName, JsonElement>.Empty.Add("settings", JsonSerializer.Deserialize<JsonElement>(json));
}
