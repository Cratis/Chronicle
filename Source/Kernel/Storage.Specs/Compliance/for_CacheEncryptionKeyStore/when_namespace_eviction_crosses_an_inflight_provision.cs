// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Compliance.for_CacheEncryptionKeyStore;

public class when_namespace_eviction_crosses_an_inflight_provision : given.a_cache_encryption_key_store
{
    readonly EncryptionKey _retiredKey = new([1], [2]);
    readonly TaskCompletionSource<EncryptionKeyAtRevision> _provision = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _failure;

    void Establish()
    {
        _actualStore.GetOrAddWithRevisionFor("store", "Tenant", "subject", _retiredKey).Returns(_provision.Task);
        _actualStore.TryGetLatestFor("store", "Tenant", "subject").Returns(Task.FromResult<EncryptionKeyAtRevision?>(null));
        _actualStore.TryGetAtRevisionFor("store", "Tenant", "subject", 1).Returns(Task.FromResult<EncryptionKeyAtRevision?>(null));
    }

    async Task Because()
    {
        var provision = _store.GetOrAddWithRevisionFor("store", "Tenant", "subject", _retiredKey);
        _store.EvictNamespaceFromCache("store", "tenant");
        _provision.SetResult(new(_retiredKey, 1));
        _failure = await Catch.Exception(async () => await provision);
    }

    [Fact] void should_not_return_the_retired_pair() => _failure.ShouldBeOfExactType<MissingEncryptionKey>();
    [Fact] async Task should_not_publish_the_retired_pair() => (await _store.TryGetLatestFor("store", "Tenant", "subject")).ShouldBeNull();
    [Fact] async Task should_not_publish_the_retired_revision() => (await _store.TryGetAtRevisionFor("store", "Tenant", "subject", 1)).ShouldBeNull();
}
