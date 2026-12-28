// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Compliance.for_CacheEncryptionKeyStore;

public class when_the_backing_store_is_temporarily_unavailable : given.a_cache_encryption_key_store
{
    static readonly EncryptionKeyFenceUnavailable _failure = EncryptionKeyFenceUnavailable.Temporarily("subject", new TimeoutException());
    Exception _latest;
    Exception _fence;

    void Establish()
    {
        _actualStore.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject").Returns(Task.FromException<EncryptionKeyAtRevision?>(_failure));
        _actualStore.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject").Returns(Task.FromException<EncryptionKeyErasure?>(_failure));
    }

    async Task Because()
    {
        _latest = await Catch.Exception(() => _store.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject"));
        _fence = await Catch.Exception(() => _store.GetErasureForRelease(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "subject"));
    }

    [Fact] void should_pass_the_failure_of_reading_the_latest_key_through() => _latest.ShouldEqual(_failure);
    [Fact] void should_pass_the_failure_of_reading_the_fence_through() => _fence.ShouldEqual(_failure);
}
