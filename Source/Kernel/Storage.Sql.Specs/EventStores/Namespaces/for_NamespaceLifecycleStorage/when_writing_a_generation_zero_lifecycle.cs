// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.for_NamespaceLifecycleStorage;

public class when_writing_a_generation_zero_lifecycle : given.a_lifecycle_storage
{
    static readonly JsonSerializerOptions _legacy = new()
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { RemoveNewProperties } }
    };

    [Fact]
    public async Task should_preserve_the_legacy_payload_byte_for_byte()
    {
        var state = Open();
        var expected = JsonSerializer.Serialize(state, _legacy);

        (await _storage.TryWrite(_name, null, state)).ShouldBeTrue();
        await using var scope = await _database.EventStore("lifecycle-store");
        var persisted = await scope.DbContext.Set<NamespaceLifecycleRow>().SingleAsync();

        persisted.Payload.ShouldEqual(expected);
        (await CreateStorage().Get(_name)).ShouldEqual(state);
    }

    static void RemoveNewProperties(JsonTypeInfo type)
    {
        if (type.Type != typeof(NamespaceLifecycle)) return;
        type.Properties.Remove(type.Properties.Single(property => property.Name == nameof(NamespaceLifecycle.StorageName)));
        type.Properties.Remove(type.Properties.Single(property => property.Name == nameof(NamespaceLifecycle.DataGeneration)));
    }
}
