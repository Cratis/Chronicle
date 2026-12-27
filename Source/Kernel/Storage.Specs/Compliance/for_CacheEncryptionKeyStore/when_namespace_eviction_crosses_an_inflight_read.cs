// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Compliance.for_CacheEncryptionKeyStore;

public class when_namespace_eviction_crosses_an_inflight_read : given.a_cache_encryption_key_store
{
    readonly TaskCompletionSource<EncryptionKeyAtRevision?> _oldRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EncryptionKeyAtRevision? _result;

    void Establish()
    {
        // Start from an explicit per-identifier generation, rather than the common floor.
        _store.EvictFromCache("store", "Tenant", "subject");
        _actualStore.TryGetLatestFor("store", "Tenant", "subject").Returns(_oldRead.Task, Task.FromResult<EncryptionKeyAtRevision?>(null));
    }

    async Task Because()
    {
        var read = _store.TryGetLatestFor("store", "Tenant", "subject");
        _store.EvictNamespaceFromCache("store", "tenant");
        _oldRead.SetResult(new(new([1], [2]), 1));
        _result = await read;
    }

    [Fact] void should_not_return_the_retired_pair() => _result.ShouldBeNull();
    [Fact] async Task should_not_publish_the_retired_pair() => (await _store.TryGetLatestFor("store", "Tenant", "subject")).ShouldBeNull();
}
