// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Compliance.for_CacheEncryptionKeyStore;

public class when_evicting_a_namespace : Specification
{
    readonly EncryptionKey _original = new([1], [2]);
    readonly EncryptionKey _replacement = new([3], [4]);
    readonly InMemoryEncryptionKeyStorage _backing = new();
    CacheEncryptionKeyStorage _cache;

    async Task Establish()
    {
        _cache = new(_backing);
        await _backing.SaveFor("store", "Tenant", "subject", _original, 1);
        await _backing.SaveFor("store", "Tenant", "subject", _original, 2);
        await _backing.SaveFor("store", "other", "subject", _original, 1);
        await _backing.SaveFor("other", "Tenant", "subject", _original, 1);
        await _cache.TryGetFor("store", "Tenant", "subject");
        await _cache.TryGetLatestFor("store", "Tenant", "subject");
        await _cache.TryGetAtRevisionFor("store", "Tenant", "subject", 1);
        await _cache.TryGetFor("store", "TENANT", "previously-absent");
        await _cache.TryGetFor("store", "other", "subject");
        await _cache.TryGetFor("other", "Tenant", "subject");

        // Change storage without invalidating the cache, as a namespace drop or a different silo would.
        await _backing.DeleteFor("store", "Tenant", "subject");
        await _backing.DeleteFor("store", "other", "subject");
        await _backing.DeleteFor("other", "Tenant", "subject");
        await _backing.SaveFor("store", "TENANT", "previously-absent", _replacement, 1);
    }

    void Because() => _cache.EvictNamespaceFromCache("store", "tenant");

    [Fact] async Task should_forget_key_material() => (await _cache.TryGetFor("store", "Tenant", "subject")).ShouldBeNull();
    [Fact] async Task should_forget_the_latest_pair() => (await _cache.TryGetLatestFor("store", "Tenant", "subject")).ShouldBeNull();
    [Fact] async Task should_forget_a_retained_revision() => (await _cache.TryGetAtRevisionFor("store", "Tenant", "subject", 1)).ShouldBeNull();
    [Fact] async Task should_forget_absences() => (await _cache.TryGetFor("store", "TENANT", "previously-absent")).ShouldEqual(_replacement);

    [Theory]
    [InlineData("store", "other")]
    [InlineData("other", "Tenant")]
    public async Task should_not_evict_unrelated_keys(string store, string name) =>
        (await _cache.TryGetFor(store, name, "subject")).ShouldEqual(_original);
}
