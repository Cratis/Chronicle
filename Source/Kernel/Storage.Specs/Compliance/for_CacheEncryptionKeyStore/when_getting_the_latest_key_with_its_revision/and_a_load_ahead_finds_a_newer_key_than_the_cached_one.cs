// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;

namespace Cratis.Chronicle.Storage.Compliance.for_CacheEncryptionKeyStore.when_getting_the_latest_key_with_its_revision;

public class and_a_load_ahead_finds_a_newer_key_than_the_cached_one : Specification
{
    readonly TaskCompletionSource<EncryptionKeyAtRevision?> _ahead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly EncryptionKeyAtRevision _older = new(new EncryptionKey([1], [2]), new EncryptionKeyRevision(1u));
    readonly EncryptionKeyAtRevision _newer = new(new EncryptionKey([3], [4]), new EncryptionKeyRevision(2u));
    IEncryptionKeyStorage _inner;
    CacheEncryptionKeyStorage _cache;
    EncryptionKeyAtRevision? _result;

    void Establish()
    {
        _inner = Substitute.For<IEncryptionKeyStorage>();
        _inner.TryGetLatestFor("store", "tenant", "subject").Returns(_ahead.Task, Task.FromResult<EncryptionKeyAtRevision?>(_older));
        _cache = new(_inner);
    }

    async Task Because()
    {
        var ahead = _cache.LoadLatestAhead("store", "tenant", "subject");
        await _cache.TryGetLatestFor("store", "tenant", "subject");
        _ahead.SetResult(_newer);
        await ahead;
        _result = await _cache.TryGetLatestFor("store", "tenant", "subject");
    }

    [Fact] void should_serve_the_newer_key() => _result.ShouldEqual(_newer);
}
