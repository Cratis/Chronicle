// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.ProtectedValues.for_ManagedEncryptionKeyProvisioner.when_ensuring_a_key_with_its_revision;

public class and_the_namespace_was_recreated : Specification
{
    readonly InMemoryEncryptionKeyStorage _backing = new();
    readonly EncryptionKey _old = new([1], [2]);
    readonly EncryptionKey _new = new([3], [4]);
    CacheEncryptionKeyStorage _cache;
    ManagedEncryptionKeyProvisioner _provisioner;
    EncryptionKeyAtRevision _result;

    async Task Establish()
    {
        _cache = new(_backing);
        var encryption = Substitute.For<IEncryption>();
        encryption.GenerateKey().Returns(_old, _new);
        _provisioner = new(_cache, encryption);
        await _provisioner.EnsureKeyWithRevisionFor("store", "tenant", "same-subject");
        await _backing.DeleteFor("store", "tenant", "same-subject");
    }

    async Task Because()
    {
        _cache.EvictNamespaceFromCache("store", "tenant");
        _result = await _provisioner.EnsureKeyWithRevisionFor("store", "tenant", "same-subject");
    }

    [Fact] void should_not_reuse_the_retired_key() => _result.Key.ShouldEqual(_new);
    [Fact] async Task should_use_the_key_in_the_recreated_namespace() =>
        (await _backing.TryGetLatestFor("store", "tenant", "same-subject")).ShouldEqual(_result);
}
