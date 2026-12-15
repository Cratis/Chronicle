// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Encryption.for_EncryptionKeyFence;

public class when_probing_for_key_state() : for_EncryptionKeyStorage.given.a_key_store(Sqlite())
{
    bool _found;

    async Task Establish() => await _harness.Storage.ReadFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "guarded");

    async Task Because() => _found = await _harness.Storage.HasKeyStateFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "guarded");

    [Fact] void should_find_an_empty_guard() => _found.ShouldBeTrue();
}
