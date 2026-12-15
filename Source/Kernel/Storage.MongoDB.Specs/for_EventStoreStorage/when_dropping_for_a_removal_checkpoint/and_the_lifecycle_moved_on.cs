// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreStorage.when_dropping_for_a_removal_checkpoint;

public class and_the_lifecycle_moved_on : given.a_removal_checkpoint
{
    void Establish() => ReadLifecycle(_removal with { Revision = _removal.Revision + 1 });

    Task Because() => _storage.DropNamespaceForIncarnation(_removal);

    [Fact] async Task should_keep_the_namespace_database() => (await _storage.NamespaceDataRemains(_removal.Namespace)).ShouldBeTrue();
}
