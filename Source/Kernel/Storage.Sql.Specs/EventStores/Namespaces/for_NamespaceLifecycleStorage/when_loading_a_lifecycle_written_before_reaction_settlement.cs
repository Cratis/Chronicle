// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.for_NamespaceLifecycleStorage;

public class when_loading_a_lifecycle_written_before_reaction_settlement : given.a_lifecycle_storage
{
    NamespaceLifecycle _previous;
    NamespaceLifecycle? _loaded;

    async Task Establish()
    {
        _previous = Open();
        (await _storage.TryWrite(_name, null, _previous)).ShouldBeTrue();
        await using var scope = await _database.EventStore("lifecycle-store");
        var row = await scope.DbContext.Set<NamespaceLifecycleRow>().SingleAsync();
        var payload = JsonNode.Parse(row.Payload)!.AsObject();
        payload.Remove(nameof(NamespaceLifecycle.ReactionsSettleThrough));
        row.Payload = payload.ToJsonString();
        await scope.DbContext.SaveChangesAsync();
    }

    async Task Because() => _loaded = await CreateStorage().Get(_name);

    [Fact] void should_preserve_the_lifecycle_with_no_watermark() => _loaded.ShouldEqual(_previous);
}
