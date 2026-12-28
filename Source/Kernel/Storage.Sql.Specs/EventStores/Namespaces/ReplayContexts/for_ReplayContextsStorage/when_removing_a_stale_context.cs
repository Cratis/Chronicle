// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReplayContexts.for_ReplayContextsStorage;

public class when_removing_a_stale_context : given.a_migrated_namespace_database
{
    ReplayContextsStorage _storage;
    ReplayContext _replacement;
    readonly Guid _oldJob = Guid.NewGuid();

    async Task Establish()
    {
        _storage = new ReplayContextsStorage(_eventStore, _namespace, _database);
        var original = new ReplayContext(
            new("read-model", ReadModelGeneration.First),
            "read-model",
            "original-revert",
            DateTimeOffset.UtcNow) { ReplayJobId = _oldJob };
        await _storage.Save(original);
        _replacement = original with { ReplayJobId = Guid.NewGuid(), RevertContainerName = "replacement-revert" };
        await _storage.Save(_replacement);
    }

    Task Because() => _storage.Remove(_replacement.Type.Identifier, _oldJob);

    [Fact] async Task should_preserve_the_replacement()
    {
        (await _storage.TryGet(_replacement.Type.Identifier)).TryPickT0(out var current, out _).ShouldBeTrue();
        current.ShouldEqual(_replacement);
    }
}
