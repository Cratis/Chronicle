// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.ProtectedValues;

/// <summary>Checks authoritative fences with a bounded, operation-local revocation lease.</summary>
public static class ReleaseKeys
{
    static readonly AsyncLocal<Memo?> _current = new();
    static TimeSpan _grace = TimeSpan.FromSeconds(5);

    /// <summary>Configure the kernel's release grace before it starts serving requests.</summary>
    /// <param name="grace">The erasure confirmation grace.</param>
    public static void Configure(TimeSpan grace)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(grace, TimeSpan.Zero);
        _grace = grace;
    }

    /// <summary>Begin a document, batch, or watch update; nested operations share its reads.</summary>
    /// <param name="timeProvider">Optional clock for this operation.</param>
    /// <param name="revocationGrace">Optional grace for this operation.</param>
    /// <returns>A scope that forgets fences on completion.</returns>
    public static IDisposable BeginScope(TimeProvider? timeProvider = null, TimeSpan? revocationGrace = null)
    {
        var previous = _current.Value;
        _current.Value ??= new Memo(timeProvider ?? TimeProvider.System, revocationGrace ?? _grace);
        return new Scope(previous);
    }

    /// <summary>Get a key only if its revision, material and staged lifecycle are not covered.</summary>
    /// <param name="storage">The key store.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="ns">The namespace.</param>
    /// <param name="identifier">The identifier.</param>
    /// <param name="cancellationToken">Cancellation of the release validation.</param>
    /// <returns>The usable key, or null when erased.</returns>
    public static async Task<EncryptionKey?> TryGetForRelease(IEncryptionKeyStorage storage, EventStoreName eventStore, EventStoreNamespaceName ns, EncryptionKeyIdentifier identifier, CancellationToken cancellationToken = default)
    {
        var pair = await TryGetPairForRelease(storage, (eventStore, ns, identifier), cancellationToken: cancellationToken);
        return pair?.Key;
    }

    /// <summary>Get a key, reporting an unavailable fence as an empty protected value.</summary>
    /// <param name="storage">The key store.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="ns">The namespace.</param>
    /// <param name="identifier">The identifier.</param>
    /// <param name="cancellationToken">Cancellation of the release validation.</param>
    /// <returns>The usable key, or null when refused.</returns>
    public static async Task<EncryptionKey?> TryGetForReleaseOrEmpty(IEncryptionKeyStorage storage, EventStoreName eventStore, EventStoreNamespaceName ns, EncryptionKeyIdentifier identifier, CancellationToken cancellationToken = default)
    {
        try
        {
            return await TryGetForRelease(storage, eventStore, ns, identifier, cancellationToken);
        }
        catch (EncryptionKeyFenceUnavailable)
        {
            Trace.TraceWarning("Encryption key fence unavailable; releasing an empty protected value.");
            return null;
        }
    }

    /// <summary>Read a bounded, single-flight fence within the current operation.</summary>
    /// <param name="storage">The key store.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="ns">The namespace.</param>
    /// <param name="identifier">The identifier.</param>
    /// <param name="cancellationToken">Cancellation of the release validation.</param>
    /// <returns>The authoritative erasure fence for this read.</returns>
    public static async Task<EncryptionKeyErasure?> GetErasureForRelease(IEncryptionKeyStorage storage, EventStoreName eventStore, EventStoreNamespaceName ns, EncryptionKeyIdentifier identifier, CancellationToken cancellationToken = default)
    {
        var memo = _current.Value ?? new Memo(TimeProvider.System, _grace);
        var fence = (await memo.Read(new(storage, eventStore, ns, identifier), memo.BeginAttempt(cancellationToken))).Fence;

        // A protocol authority initializes an empty fence for provisioning; that is not evidence of erasure.
        var isEmptyFence = fence is { NewKeyAllowed: true, Lifecycle: 1, ErasedLifecycle: 0 } &&
            fence.ErasedThrough.Value == 0 && fence.ErasedKeyFingerprints.Count == 0;
        return isEmptyFence ? null : fence;
    }

    /// <summary>Revalidate all material immediately before the synchronous hand-off.</summary>
    /// <typeparam name="T">The released result.</typeparam>
    /// <param name="handoff">The synchronous hand-off, with no intervening await.</param>
    /// <param name="cancellationToken">Cancellation of the release validation.</param>
    /// <returns>The value produced by the hand-off.</returns>
    /// <exception cref="EncryptionKeyErased">Material was erased during this operation.</exception>
    public static async Task<T> Complete<T>(Func<T> handoff, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var memo = _current.Value;
        if (memo is null) return handoff();
        var attempt = memo.BeginAttempt(cancellationToken);
        var stalePasses = 0;
        while (true)
        {
            attempt.Check();
            var uses = memo.Uses.Keys.ToArray();
            var observations = memo.Observations?.ToArray() ?? [];
            var checkedReads = await memo.ReadAll(uses.Select(use => use.Key).Concat(observations.Select(observation => observation.Key)), attempt, refreshAll: stalePasses >= 2);
            foreach (var use in uses)
            {
                var snapshot = checkedReads[use.Key];
                if (snapshot.Fence.Covers(use.Pair)) throw new EncryptionKeyErased(use.Key.Identifier, snapshot.Fence!);
            }

            foreach (var (key, observe) in observations)
            {
                observe(checkedReads[key].Fence);
            }

            // Refresh can itself stall. All reads must still be inside the lease at the actual hand-off.
            attempt.Check();
            if (checkedReads.Values.All(memo.IsFresh)) return handoff();
            stalePasses++;
        }
    }

    /// <summary>Track provisioned material until the append hand-off.</summary>
    /// <param name="storage">The key store.</param>
    /// <param name="address">The event store, namespace and identifier of the key.</param>
    /// <param name="pair">The provisioned revision.</param>
    public static void Track(IEncryptionKeyStorage storage, (EventStoreName EventStore, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier) address, EncryptionKeyAtRevision pair)
    {
        if (_current.Value is { } memo) memo.Uses[(new(storage, address.EventStore, address.Namespace, address.Identifier), pair)] = true;
    }

    /// <summary>
    /// Observe a lease-validated fence at completion without treating erasure as an exception.
    /// </summary>
    /// <param name="storage">The authoritative key storage.</param>
    /// <param name="address">The protected key address.</param>
    /// <param name="observe">The synchronous settlement observation, refreshed whenever its lease expires.</param>
    /// <exception cref="InvalidOperationException">No release scope is active.</exception>
    internal static void ObserveForCompletion(IEncryptionKeyStorage storage, (EventStoreName EventStore, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier) address, Action<EncryptionKeyErasure?> observe)
    {
        var memo = _current.Value ?? throw new InvalidOperationException("A release scope is required.");
        (memo.Observations ??= []).Add((new(storage, address.EventStore, address.Namespace, address.Identifier), observe));
    }

    /// <summary>Reads an allowed key pair and registers it for release-time lease validation.</summary>
    /// <param name="storage">The key storage.</param>
    /// <param name="address">The key identity.</param>
    /// <param name="revision">A recorded or fallback revision, or null for latest.</param>
    /// <param name="cancellationToken">Cancellation of the read.</param>
    /// <returns>The pair, or null when absent or erased.</returns>
    internal static async Task<EncryptionKeyAtRevision?> TryGetPairForRelease(
        IEncryptionKeyStorage storage,
        (EventStoreName EventStore, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier) address,
        EncryptionKeyRevision? revision = null,
        CancellationToken cancellationToken = default)
    {
        var memo = _current.Value ?? new Memo(TimeProvider.System, _grace);
        var attempt = memo.BeginAttempt(cancellationToken);
        var key = new FenceKey(storage, address.EventStore, address.Namespace, address.Identifier);
        var before = await memo.Read(key, attempt);
        if (IsErased(revision, before.Fence)) return null;
        attempt.Check();
        var pair = await ReadPair(storage, address, revision, attempt, cancellationToken);
        return await TrackPair(memo, key, pair, attempt);
    }

    static async Task<EncryptionKeyAtRevision?> ReadPair(
        IEncryptionKeyStorage storage,
        (EventStoreName EventStore, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier) address,
        EncryptionKeyRevision? revision,
        ReleaseAttempt attempt,
        CancellationToken cancellationToken)
    {
        try
        {
            return await attempt.Wait(revision is null
                ? storage.TryGetLatestFor(address.EventStore, address.Namespace, address.Identifier)
                : storage.TryGetAtRevisionFor(address.EventStore, address.Namespace, address.Identifier, revision));
        }
        catch (Exception error) when (IsStorageFailure(error, cancellationToken))
        {
            // Not a fence failure: lenient releases turn that into an empty value, and this one must keep failing.
            throw new EncryptionKeyStorageUnavailable(address.Identifier, [error]);
        }
    }

    static bool IsStorageFailure(Exception error, CancellationToken cancellationToken) => error switch
    {
        EncryptionKeyFenceUnavailable or EncryptionKeyStorageUnavailable or EncryptionKeyStoreNotResponding or EncryptionKeyErased => false,
        OperationCanceledException => !cancellationToken.IsCancellationRequested,
        _ => true
    };

    static async Task<EncryptionKeyAtRevision?> TrackPair(Memo memo, FenceKey key, EncryptionKeyAtRevision? pair, ReleaseAttempt attempt)
    {
        while (true)
        {
            var snapshot = await memo.Read(key, attempt);
            attempt.Check();
            if (!memo.IsFresh(snapshot)) continue;
            if (pair is null || snapshot.Fence.Covers(pair)) return null;
            memo.Uses[(key, pair)] = true;
            return pair;
        }
    }

    static bool IsErased(EncryptionKeyRevision? revision, EncryptionKeyErasure? fence) =>
        revision is not null && revision.Value <= (fence?.ErasedThrough.Value ?? 0);

    sealed record FenceKey(IEncryptionKeyStorage Storage, EventStoreName EventStore, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier);
    sealed record Snapshot(EncryptionKeyErasure? Fence, ulong Version, long Started, DateTimeOffset WallStarted);

    sealed class Memo(TimeProvider clock, TimeSpan grace)
    {
        readonly ConcurrentDictionary<FenceKey, Lazy<Task<Snapshot>>> _reads = new(new FenceKeyComparer());
        readonly TimeSpan _lease = grace > TimeSpan.Zero ? grace / 2 : throw new ArgumentOutOfRangeException(nameof(grace));
        Exception? _failure;

        public ConcurrentDictionary<(FenceKey Key, EncryptionKeyAtRevision Pair), bool> Uses { get; } = new();

        public List<(FenceKey Key, Action<EncryptionKeyErasure?> Observe)>? Observations { get; set; }

        public bool IsFresh(Snapshot snapshot) =>
            clock.GetElapsedTime(snapshot.Started) <= _lease && clock.GetUtcNow() - snapshot.WallStarted <= _lease;

        /// <summary>Share one overall budget across every retry and key in a validation.</summary>
        /// <param name="cancellationToken">Cancellation of the release.</param>
        /// <returns>The bounded validation attempt.</returns>
        public ReleaseAttempt BeginAttempt(CancellationToken cancellationToken) => new(clock, grace * 3, cancellationToken);

        public Task<Dictionary<FenceKey, Snapshot>> ReadAll(IEnumerable<FenceKey> keys, ReleaseAttempt attempt, bool refreshAll)
        {
            const int maxConcurrentReads = 32;
            var distinctKeys = keys.Distinct(new FenceKeyComparer()).ToArray();
            if (refreshAll)
            {
                // Batched retries could not keep every fence fresh; align all read starts in one wave.
                foreach (var key in distinctKeys) _reads.TryRemove(key, out _);
            }

            var batches = distinctKeys.Chunk(refreshAll ? int.MaxValue : maxConcurrentReads);
            return ReadBatches(batches, attempt);
        }

        public async Task<Snapshot> Read(FenceKey key, ReleaseAttempt attempt)
        {
            while (true)
            {
                attempt.Check();
                if (_failure is { } failure) throw new EncryptionKeyFenceUnavailable(failure);
                var pending = _reads.GetOrAdd(key, static (scope, memo) => new(() => memo.ReadFresh(scope)), this);
                Snapshot snapshot;
                try
                {
                    snapshot = await attempt.Wait(pending.Value);
                }
                catch (Exception error)
                {
                    _failure = error;
                    _reads.Clear();
                    throw;
                }

                if (IsFresh(snapshot)) return snapshot;
                _reads.TryRemove(new KeyValuePair<FenceKey, Lazy<Task<Snapshot>>>(key, pending));
            }
        }

        async Task<Dictionary<FenceKey, Snapshot>> ReadBatches(IEnumerable<FenceKey[]> batches, ReleaseAttempt attempt)
        {
            var snapshots = new Dictionary<FenceKey, Snapshot>(new FenceKeyComparer());
            foreach (var batch in batches)
            {
                var reads = await Task.WhenAll(batch.Select(key => Read(key, attempt)));
                for (var index = 0; index < batch.Length; index++)
                {
                    snapshots.Add(batch[index], reads[index]);
                }
            }

            return snapshots;
        }

        async Task<Snapshot> ReadFresh(FenceKey key)
        {
            var started = clock.GetTimestamp();
            var wallStarted = clock.GetUtcNow();
            try
            {
                var fence = await key.Storage.GetErasureForRelease(key.EventStore, key.Namespace, key.Identifier);
                return new(fence, fence?.Version ?? 0, started, wallStarted);
            }
            catch (EncryptionKeyStoreNotResponding error)
            {
                throw EncryptionKeyFenceUnavailable.Temporarily(key.Identifier, error.InnerException ?? error);
            }
            catch (Exception error) when (error is not EncryptionKeyFenceUnavailable)
            {
                throw new EncryptionKeyFenceUnavailable(error);
            }
        }
    }

    sealed class FenceKeyComparer : IEqualityComparer<FenceKey>
    {
        public bool Equals(FenceKey? x, FenceKey? y) => x is not null && y is not null && ReferenceEquals(x.Storage, y.Storage) &&
            x.EventStore == y.EventStore && x.Namespace == y.Namespace && x.Identifier == y.Identifier;

        public int GetHashCode(FenceKey obj) => HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj.Storage), obj.EventStore, obj.Namespace, obj.Identifier);
    }

    sealed class Scope(Memo? previous) : IDisposable
    {
        public void Dispose() => _current.Value = previous;
    }
}
