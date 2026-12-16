// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Storage.InMemory.Compliance.for_EncryptionKeyStorage;

public class when_probing_for_key_state : Specification
{
    static readonly EventStoreName _store = "store";
    static readonly EventStoreNamespaceName _namespace = "namespace";
    static readonly EncryptionKeyIdentifier _guarded = "guarded";
    IEncryptionKeyStorage _storage;
    bool _foundGuard;
    bool _foundAbsent;

    async Task Establish()
    {
        var storage = new EncryptionKeyStorage();
        await storage.ReadFor(_store, _namespace, _guarded);
        _storage = storage;
    }

    async Task Because()
    {
        _foundGuard = await _storage.HasKeyStateFor(_store, _namespace, _guarded);
        _foundAbsent = await _storage.HasKeyStateFor(_store, _namespace, "not-stored");
    }

    [Fact] void should_distinguish_an_empty_guard_from_absence() => (_foundGuard, _foundAbsent).ShouldEqual((true, false));
}
