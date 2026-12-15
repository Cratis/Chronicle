// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreStorage.when_dropping_for_a_removal_checkpoint;

public class and_the_checkpoint_is_current : given.a_removal_checkpoint
{
    void Establish() => ReadLifecycle();

    Task Because() => _storage.DropNamespaceForIncarnation(_removal);

    [Fact] async Task should_drop_the_namespace_database() => (await _storage.NamespaceDataRemains(_removal.Namespace)).ShouldBeFalse();
}
