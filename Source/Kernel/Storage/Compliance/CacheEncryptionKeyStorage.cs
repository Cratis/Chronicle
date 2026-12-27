// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Compliance;

/// <summary>
/// Represents an implementation of <see cref="IEncryptionKeyStorage"/> that works as a configurable cache in front of another <see cref="IEncryptionKeyStorage"/>.
/// </summary>
/// <remarks>
/// <para>
/// Initializes a new instance of the <see cref="CacheEncryptionKeyStorage"/> class.
/// </para>
/// <para>
/// Alongside the cache of present keys, a short-lived negative cache remembers recently observed absences so a
/// repeatedly requested missing key does not hit the backing store on every lookup. The negative cache has a bounded
/// time-to-live because a key can be provisioned on another silo; once the entry expires the store is queried again.
/// Provisioning a key locally clears its negative entry immediately.
/// </para>
/// <para>
/// Every read releases the lock while it waits on the backing store, so a deletion, an eviction or a save can land in
/// that window. Each identifier therefore carries a local generation that advances on every mutation: a read captures
/// the generation before it releases the lock and only writes to the cache when the generation is unchanged once it
/// re-acquires it. Without that guard an in-flight read resurrects a key that was just erased, which for a
/// crypto-shredding key store means a completed right-to-erasure silently comes undone, and a read that started before
/// a rotation writes the superseded key back over the one that was just saved.
/// </para>
/// <para>
/// A deletion advances the generation twice - once before the backing store is asked to erase, and once after the
/// erase is durable. Only the second one closes the window: a read that misses the cache after the first advance and
/// reaches the backing store before the erase lands still holds the key, and still sees the generation it captured.
/// Cached keys have no time-to-live, so an entry written in that window would never be removed again.
/// </para>
/// <para>
/// Recording an erasure invalidates exactly like a deletion does, and for the same reason: the fence is written
/// before the key material is destroyed, so between those two steps the backing store still holds a key this cache
/// would otherwise keep serving. Erasure state itself is never cached - release and provisioning must read the
/// backing store because a stale "not erased" is the one answer that must never be given.
/// </para>
/// <para>
/// This makes the decorator self-sufficient for the store it wraps. It says nothing about caches on other silos -
/// those are reached by the cluster-wide eviction the erasure issues - and nothing about keys a peer store can heal
/// back into the wrapped store afterwards.
/// </para>
/// </remarks>
/// <param name="actualKeyStore">Actual <see cref="IEncryptionKeyStorage"/>.</param>
/// <param name="timeProvider">Optional <see cref="TimeProvider"/> used to expire negative cache entries; defaults to <see cref="TimeProvider.System"/>.</param>
/// <param name="negativeCacheTimeToLive">Optional duration an absence is remembered; defaults to <see cref="DefaultNegativeCacheTimeToLive"/>.</param>
public class CacheEncryptionKeyStorage(
    IEncryptionKeyStorage actualKeyStore,
    TimeProvider? timeProvider = null,
    TimeSpan? negativeCacheTimeToLive = null) : IEncryptionKeyStorage, IEvictEncryptionKeyCache
{
    /// <summary>
    /// Gets the default duration an absent key is remembered before the backing store is queried for it again.
    /// </summary>
    public static readonly TimeSpan DefaultNegativeCacheTimeToLive = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Each material, pair, absence and generation map retains at most 10,000 entries. Revision entries count
    /// separately so a single identifier with many revisions cannot bypass the bound. Material is evicted oldest-first.
    /// </summary>
    internal const int CacheCapacity = 10_000;

    /// <summary>
    /// Sweep expired absences every 256 cache operations, including hits for unrelated identifiers.
    /// </summary>
    internal const int SweepInterval = 256;

    readonly BoundedEncryptionKeyCache<Key, EncryptionKey> _keys = new(CacheCapacity);
    readonly BoundedEncryptionKeyCache<KeyScope, EncryptionKeyAtRevision> _latestPairs = new(CacheCapacity);
    readonly BoundedEncryptionKeyCache<Key, EncryptionKeyAtRevision> _revisionPairs = new(CacheCapacity);
    readonly BoundedEncryptionKeyCache<Key, DateTimeOffset> _absentKeys = new(CacheCapacity);
    readonly Dictionary<KeyScope, long> _generations = [];
    readonly Lock _lock = new();
    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    readonly TimeSpan _negativeCacheTimeToLive = negativeCacheTimeToLive ?? DefaultNegativeCacheTimeToLive;
    long _generationClock;
    long _generationFloor;
    int _operationsSinceSweep;

    /// <inheritdoc/>
    public IReadOnlyList<EncryptionKeyStorageCapability> Capabilities => actualKeyStore.Capabilities;

    /// <inheritdoc/>
    public bool KeepsInternalSecretsOutsideTheEventStoreDatabases => actualKeyStore.KeepsInternalSecretsOutsideTheEventStoreDatabases;

    /// <inheritdoc/>
    public EncryptionKeyFenceGuarantees FenceGuarantees => actualKeyStore.FenceGuarantees;

    /// <summary>
    /// Gets a consistent snapshot of the retained entry counts.
    /// </summary>
    internal (int Keys, int LatestPairs, int RevisionPairs, int AbsentKeys, int Generations) Counts
    {
        get
        {
            lock (_lock)
            {
                return (_keys.Count, _latestPairs.Count, _revisionPairs.Count, _absentKeys.Count, _generations.Count);
            }
        }
    }

    /// <inheritdoc/>
    public Task<EncryptionKeyErasureRequest?> GetErasureRequestFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, string requestId) =>
        actualKeyStore.GetErasureRequestFor(eventStore, eventStoreNamespace, identifier, requestId);

    /// <inheritdoc/>
    public Task<EncryptionKeyErasure?> GetFenceFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        actualKeyStore.GetFenceFor(eventStore, eventStoreNamespace, identifier);

    /// <inheritdoc/>
    public Task AuthorizeConfirmedSuccessorFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        Mutate(eventStore, eventStoreNamespace, identifier, () => actualKeyStore.AuthorizeConfirmedSuccessorFor(eventStore, eventStoreNamespace, identifier));

    /// <inheritdoc/>
    public Task CompactErasureRequestsFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, int retain = 32) =>
        Mutate(eventStore, eventStoreNamespace, identifier, () => actualKeyStore.CompactErasureRequestsFor(eventStore, eventStoreNamespace, identifier, retain));

    /// <inheritdoc/>
    public Task RecordErasureFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyErasureRequest request) =>
        Mutate(eventStore, eventStoreNamespace, identifier, () => actualKeyStore.RecordErasureFor(eventStore, eventStoreNamespace, identifier, request));

    /// <inheritdoc/>
    public Task DeleteThroughFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, string requestId) =>
        Mutate(eventStore, eventStoreNamespace, identifier, () => actualKeyStore.DeleteThroughFor(eventStore, eventStoreNamespace, identifier, requestId));

    /// <inheritdoc/>
    public Task ConfirmErasureFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, string requestId) =>
        Mutate(eventStore, eventStoreNamespace, identifier, () => actualKeyStore.ConfirmErasureFor(eventStore, eventStoreNamespace, identifier, requestId));

    /// <inheritdoc/>
    public Task AllowNewKeyFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, ulong observedVersion, uint observedLifecycle) =>
        Mutate(eventStore, eventStoreNamespace, identifier, () => actualKeyStore.AllowNewKeyFor(eventStore, eventStoreNamespace, identifier, observedVersion, observedLifecycle));

    /// <inheritdoc/>
    public async Task DeleteFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        Invalidate(scope, revision);

        try
        {
            await actualKeyStore.DeleteFor(eventStore, eventStoreNamespace, identifier, revision);
        }
        finally
        {
            // Invalidating again once the erase has landed is what actually closes the window - the first
            // invalidation only narrows it, because a read that misses the cache after it can still reach the backing
            // store while the key is there and then cache what it found. Invalidating in a finally covers a failed
            // erase too: a backing store that throws may still have removed some revisions, and the cache must not
            // keep serving what may already be gone.
            Invalidate(scope, revision);
        }
    }

    /// <inheritdoc/>
    public void EvictFromCache(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        Invalidate(new KeyScope(eventStore, eventStoreNamespace, identifier), revision: null);

    /// <inheritdoc/>
    public Task<EncryptionKeyErasure?> GetErasureForRelease(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        actualKeyStore.GetErasureForRelease(eventStore, eventStoreNamespace, identifier);

    /// <inheritdoc/>
    public Task<EncryptionKeyErasure?> GetErasureFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        actualKeyStore.GetErasureFor(eventStore, eventStoreNamespace, identifier);

    /// <inheritdoc/>
    public async Task RecordErasureFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        Invalidate(scope, revision: null);

        try
        {
            await actualKeyStore.RecordErasureFor(eventStore, eventStoreNamespace, identifier);
        }
        finally
        {
            // The fence lands before the key material is destroyed, so a read that missed the cache after the first
            // invalidation can still reach the backing store while the key is there and cache what it found.
            // Invalidating again once the fence is durable is what closes that window - the same shape the deletion
            // uses, and for the same reason.
            Invalidate(scope, revision: null);
        }
    }

    /// <inheritdoc/>
    public async Task AllowNewKeyFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier)
    {
        await actualKeyStore.AllowNewKeyFor(eventStore, eventStoreNamespace, identifier);

        // A remembered absence is what stops the next append reaching the store to provision the new lifecycle's
        // key, so the authorization has to clear it rather than wait out the negative cache's time-to-live.
        Invalidate(new KeyScope(eventStore, eventStoreNamespace, identifier), revision: null);
    }

    /// <inheritdoc/>
    /// <remarks>Internal secrets are not cached here; the callers that use them keep their own derived state.</remarks>
    public Task<EncryptionKey> GetOrAddInternalSecretFor(EventStoreName eventStore, InternalSecretPurpose purpose, EncryptionKey candidate) =>
        actualKeyStore.GetOrAddInternalSecretFor(eventStore, purpose, candidate);

    /// <inheritdoc/>
    public async Task<EncryptionKey> GetOrAddFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKey key)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        var cacheKey = new Key(scope, EncryptionKeyRevision.Latest);
        long generation;

        lock (_lock)
        {
            Maintain();
            if (_keys.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }

            generation = GenerationFor(scope);
        }

        var provisioned = await actualKeyStore.GetOrAddFor(eventStore, eventStoreNamespace, identifier, key);
        lock (_lock)
        {
            if (CanPublishProvision(scope, generation))
            {
                _keys.Set(cacheKey, provisioned);
                _absentKeys.Remove(cacheKey);
            }
        }

        return generation == GenerationForRead(scope) ? provisioned : await GetFor(eventStore, eventStoreNamespace, identifier);
    }

    /// <inheritdoc/>
    public Task<EncryptionKeyAtRevision?> TryGetLatestFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        LoadLatest(eventStore, eventStoreNamespace, identifier, isAhead: false);

    /// <inheritdoc/>
    public async Task<EncryptionKeyAtRevision?> TryGetAtRevisionFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision revision)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        var cacheKey = new Key(scope, revision);
        long generation;
        lock (_lock)
        {
            Maintain();
            if (_revisionPairs.TryGetValue(cacheKey, out var cached)) return cached;
            if (_latestPairs.TryGetValue(scope, out var latest) && latest.Revision == revision) return latest;
            if (IsRememberedAbsent(cacheKey)) return null;
            generation = GenerationFor(scope);
        }

        var pair = await actualKeyStore.TryGetAtRevisionFor(eventStore, eventStoreNamespace, identifier, revision);
        lock (_lock)
        {
            if (generation == GenerationFor(scope))
            {
                if (pair is not null) _revisionPairs.Set(cacheKey, pair);
                else RememberAbsent(cacheKey);
            }
        }

        return generation == GenerationForRead(scope) ? pair : await TryGetAtRevisionFor(eventStore, eventStoreNamespace, identifier, revision);
    }

    /// <inheritdoc/>
    public async Task<EncryptionKeyAtRevision> GetOrAddWithRevisionFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKey key)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        long generation;
        lock (_lock)
        {
            Maintain();
            if (_latestPairs.TryGetValue(scope, out var cached))
            {
                return cached;
            }

            generation = GenerationFor(scope);
        }

        var pair = await actualKeyStore.GetOrAddWithRevisionFor(eventStore, eventStoreNamespace, identifier, key);
        lock (_lock)
        {
            if (CanPublishProvision(scope, generation))
            {
                CachePair(scope, pair);
                var cacheKey = new Key(scope, pair.Revision);
                _keys.Set(cacheKey, pair.Key);
                _absentKeys.Remove(cacheKey);
            }
        }

        if (generation == GenerationForRead(scope))
        {
            return pair;
        }

        return await TryGetLatestFor(eventStore, eventStoreNamespace, identifier) ?? throw new MissingEncryptionKey(identifier);
    }

    /// <inheritdoc/>
    public async Task<EncryptionKey?> TryGetFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        var cacheKey = new Key(scope, revision ?? EncryptionKeyRevision.Latest);
        long generation;

        lock (_lock)
        {
            Maintain();
            if (_keys.TryGetValue(cacheKey, out var encryptionKey))
            {
                return encryptionKey;
            }

            if (IsRememberedAbsent(cacheKey))
            {
                return null;
            }

            generation = GenerationFor(scope);
        }

        var key = await actualKeyStore.TryGetFor(eventStore, eventStoreNamespace, identifier, revision);
        lock (_lock)
        {
            if (generation == GenerationFor(scope) && key is not null)
            {
                _keys.Set(cacheKey, key);
                _absentKeys.Remove(cacheKey);
            }
            else if (generation == GenerationFor(scope))
            {
                RememberAbsent(cacheKey);
            }
        }

        return generation == GenerationForRead(scope) ? key : await TryGetFor(eventStore, eventStoreNamespace, identifier, revision);
    }

    /// <inheritdoc/>
    public async Task<EncryptionKey> GetFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null) =>
        await TryGetFor(eventStore, eventStoreNamespace, identifier, revision) ?? throw new MissingEncryptionKey(identifier);

    /// <inheritdoc/>
    public Task<bool> HasKeyStateFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        actualKeyStore.HasKeyStateFor(eventStore, eventStoreNamespace, identifier);

    /// <inheritdoc/>
    public async Task<bool> HasFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKeyRevision? revision = null)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        var cacheKey = new Key(scope, revision ?? EncryptionKeyRevision.Latest);
        long generation;

        lock (_lock)
        {
            Maintain();
            if (_keys.ContainsKey(cacheKey))
            {
                return true;
            }

            if (IsRememberedAbsent(cacheKey))
            {
                return false;
            }

            generation = GenerationFor(scope);
        }

        var has = await actualKeyStore.HasFor(eventStore, eventStoreNamespace, identifier, revision);
        if (!has)
        {
            lock (_lock)
            {
                if (generation == GenerationFor(scope))
                {
                    RememberAbsent(cacheKey);
                }
            }
        }

        return has;
    }

    /// <inheritdoc/>
    public async Task SaveFor(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, EncryptionKey key, EncryptionKeyRevision? revision = null)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        long generation;
        lock (_lock)
        {
            Invalidate(scope, revision);
            generation = GenerationFor(scope);
        }

        await actualKeyStore.SaveFor(eventStore, eventStoreNamespace, identifier, key, revision);
        lock (_lock)
        {
            var canPublish = generation == GenerationFor(scope);

            // A pruned generation may mismatch without a mutation of this subject. Always invalidate
            // reads cached while the save was in flight, even when publishing the saved value is unsafe.
            Invalidate(scope, revision);
            if (!canPublish)
            {
                return;
            }

            _keys.Set(new Key(scope, EncryptionKeyRevision.Latest), key);
            if (!IsLatest(revision))
            {
                _keys.Set(new Key(scope, revision!), key);
            }
        }
    }

    /// <summary>
    /// Loads the latest key into the cache before anyone has asked for it.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The identifier.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A missing key is not remembered. It may be created on another silo right after this, and a value written with it
    /// must not be treated as unreadable because of a load that nobody needed. For the same reason, a key that an
    /// ordinary load has cached in the meantime is kept.
    /// </remarks>
    internal Task LoadLatestAhead(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier) =>
        LoadLatest(eventStore, eventStoreNamespace, identifier, isAhead: true);

    static bool IsLatest(EncryptionKeyRevision? revision) => revision is null || revision == EncryptionKeyRevision.Latest;

    static void RemoveAllFor<TValue>(BoundedEncryptionKeyCache<Key, TValue> map, KeyScope scope)
    {
        foreach (var key in map.Keys.Where(_ => _.Scope == scope).ToList())
        {
            map.Remove(key);
        }
    }

    async Task<EncryptionKeyAtRevision?> LoadLatest(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, bool isAhead)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        var cacheKey = new Key(scope, EncryptionKeyRevision.Latest);
        long generation;
        lock (_lock)
        {
            Maintain();
            if (_latestPairs.TryGetValue(scope, out var cached))
            {
                return cached;
            }

            if (IsRememberedAbsent(cacheKey))
            {
                return null;
            }

            generation = GenerationFor(scope);
        }

        var pair = await actualKeyStore.TryGetLatestFor(eventStore, eventStoreNamespace, identifier);
        lock (_lock)
        {
            if (generation == GenerationFor(scope))
            {
                if (pair is not null)
                {
                    // Another silo can create a key between two loads that overlap, so a load ahead keeps the newest of them.
                    if (!isAhead || !_latestPairs.TryGetValue(scope, out var cached) || pair.Revision.Value > cached.Revision.Value) CachePair(scope, pair);
                }
                else if (!isAhead)
                {
                    RememberAbsent(cacheKey);
                }
            }
        }

        return generation == GenerationForRead(scope) ? pair : await LoadLatest(eventStore, eventStoreNamespace, identifier, isAhead);
    }

    async Task Mutate(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier, Func<Task> mutation)
    {
        var scope = new KeyScope(eventStore, eventStoreNamespace, identifier);
        Invalidate(scope, revision: null);
        try
        {
            await mutation();
        }
        finally
        {
            Invalidate(scope, revision: null);
        }
    }

    void Invalidate(KeyScope scope, EncryptionKeyRevision? revision)
    {
        lock (_lock)
        {
            Maintain();
            AdvanceGeneration(scope);
            _latestPairs.Remove(scope);

            if (IsLatest(revision))
            {
                RemoveAllFor(_keys, scope);
                RemoveAllFor(_revisionPairs, scope);
                RemoveAllFor(_absentKeys, scope);
                return;
            }

            var specific = new Key(scope, revision!);
            var latest = new Key(scope, EncryptionKeyRevision.Latest);
            _keys.Remove(specific);
            _revisionPairs.Remove(specific);
            _keys.Remove(latest);
            _absentKeys.Remove(specific);
            _absentKeys.Remove(latest);
        }
    }

    bool CanPublishProvision(KeyScope scope, long generation)
    {
        if (generation == GenerationFor(scope))
        {
            return true;
        }

        // Provisioning can write to storage. A mismatch prevents publication, not completion invalidation.
        Invalidate(scope, revision: null);
        return false;
    }

    void CachePair(KeyScope scope, EncryptionKeyAtRevision pair)
    {
        var latest = new Key(scope, EncryptionKeyRevision.Latest);
        _latestPairs.Set(scope, pair);
        _absentKeys.Remove(latest);
    }

    long GenerationForRead(KeyScope scope)
    {
        lock (_lock)
        {
            return GenerationFor(scope);
        }
    }

    long GenerationFor(KeyScope scope) => _generations.GetValueOrDefault(scope, _generationFloor);

    void AdvanceGeneration(KeyScope scope)
    {
        if (_generations.Count == CacheCapacity)
        {
            // Never reset a pruned scope to a generation an in-flight operation could have captured. Clearing
            // all entries after raising the floor only causes safe, spurious mismatches for unrelated operations.
            _generationFloor = ++_generationClock;
            _generations.Clear();
        }

        _generations[scope] = ++_generationClock;
    }

    void Maintain()
    {
        if (++_operationsSinceSweep < SweepInterval)
        {
            return;
        }

        _operationsSinceSweep = 0;
        var now = _timeProvider.GetUtcNow();
        foreach (var key in _absentKeys.Keys.Where(key => _absentKeys.TryGetValue(key, out var expiresAt) && expiresAt <= now).ToList())
        {
            _absentKeys.Remove(key);
        }
    }

    bool IsRememberedAbsent(Key cacheKey)
    {
        if (_absentKeys.TryGetValue(cacheKey, out var expiresAt))
        {
            if (_timeProvider.GetUtcNow() < expiresAt)
            {
                return true;
            }

            _absentKeys.Remove(cacheKey);
        }

        return false;
    }

    void RememberAbsent(Key cacheKey) => _absentKeys.Set(cacheKey, _timeProvider.GetUtcNow() + _negativeCacheTimeToLive);

    sealed record KeyScope(EventStoreName EventStore, EventStoreNamespaceName EventStoreNamespace, EncryptionKeyIdentifier Identifier);

    sealed record Key(KeyScope Scope, EncryptionKeyRevision Revision);
}
