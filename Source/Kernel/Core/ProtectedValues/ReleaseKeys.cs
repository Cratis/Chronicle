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
    /// <summary>The maximum number of fences one operation starts reading at a time.</summary>
    internal const int MaxConcurrentReads = 32;

    static readonly AsyncLocal<Scope?> _current = new();
    static TimeSpan _grace = TimeSpan.FromSeconds(5);

    /// <summary>Configure the kernel's release grace before it starts serving requests.</summary>
    /// <param name="grace">The erasure confirmation grace.</param>
    public static void Configure(TimeSpan grace)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(grace, TimeSpan.Zero);
        _grace = grace;
    }

    /// <summary>Begin a document, batch, or watch update; nested operations share its reads.</summary>
    /// <remarks>
    /// Completing a nested scope validates only the keys used inside it. The outermost scope knows every key and
    /// must therefore always hand its result over through <see cref="Complete{T}"/>.
    /// </remarks>
    /// <param name="timeProvider">Optional clock for this operation.</param>
    /// <param name="revocationGrace">Optional grace for this operation.</param>
    /// <returns>A scope that forgets fences on completion.</returns>
    public static IDisposable BeginScope(TimeProvider? timeProvider = null, TimeSpan? revocationGrace = null)
    {
        var previous = _current.Value;
        _current.Value = new Scope(previous?.Memo ?? new Memo(timeProvider ?? TimeProvider.System, revocationGrace ?? _grace), previous);
        return new ScopeLifetime(previous);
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
        var memo = _current.Value?.Memo ?? new Memo(TimeProvider.System, _grace);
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
        if (_current.Value is not { } scope) return handoff();
        var memo = scope.Memo;
        var attempt = memo.BeginAttempt(cancellationToken);
        var stalePasses = 0;
        while (true)
        {
            attempt.Check();
            var uses = scope.Uses.Keys.ToArray();
            var observations = scope.Observations?.ToArray() ?? [];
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
        _current.Value?.Use(new(storage, address.EventStore, address.Namespace, address.Identifier), pair);
    }

    /// <summary>
    /// Start reading a fence that the current scope is expected to need, without waiting for it.
    /// </summary>
    /// <param name="storage">The key storage.</param>
    /// <param name="address">The key identity.</param>
    /// <remarks>
    /// The read is the same strict read, and is trusted for the same time, as one made on first use. A failure is
    /// reported only when the key is used. Without a scope, or with the maximum number of early reads already
    /// running, nothing is started and the fence is read on first use.
    /// </remarks>
    internal static void BeginReading(IEncryptionKeyStorage storage, (EventStoreName EventStore, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier) address) =>
        _current.Value?.Memo.BeginReading(new(storage, address.EventStore, address.Namespace, address.Identifier));

    /// <summary>
    /// Wait for the reads started by <see cref="BeginReading"/>, so that they do not outlive the operation that started them.
    /// </summary>
    /// <returns>Awaitable task. It never fails; a failed read is reported by the release that uses its key.</returns>
    /// <remarks>
    /// Call it before <see cref="Complete{T}"/>, never between the final check and the hand-off. Storage reads cannot be
    /// cancelled, so a read is given up on once it has run for as long as a release would have waited for it.
    /// </remarks>
    internal static Task SettleEarlyReads() => _current.Value?.Memo.SettleEarlyReads() ?? Task.CompletedTask;

    /// <summary>
    /// Observe a lease-validated fence at completion without treating erasure as an exception.
    /// </summary>
    /// <param name="storage">The authoritative key storage.</param>
    /// <param name="address">The protected key address.</param>
    /// <param name="observe">The synchronous settlement observation, refreshed whenever its lease expires.</param>
    /// <exception cref="InvalidOperationException">No release scope is active.</exception>
    internal static void ObserveForCompletion(IEncryptionKeyStorage storage, (EventStoreName EventStore, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier) address, Action<EncryptionKeyErasure?> observe)
    {
        var scope = _current.Value ?? throw new InvalidOperationException("A release scope is required.");
        scope.Observe(new(storage, address.EventStore, address.Namespace, address.Identifier), observe);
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
        var scope = _current.Value ?? new Scope(new Memo(TimeProvider.System, _grace), null);
        var memo = scope.Memo;
        var attempt = memo.BeginAttempt(cancellationToken);
        var key = new FenceKey(storage, address.EventStore, address.Namespace, address.Identifier);
        var before = await memo.Read(key, attempt);
        if (IsErased(revision, before.Fence)) return null;
        attempt.Check();
        var pair = await attempt.Wait(revision is null
            ? storage.TryGetLatestFor(address.EventStore, address.Namespace, address.Identifier)
            : storage.TryGetAtRevisionFor(address.EventStore, address.Namespace, address.Identifier, revision));
        return await TrackPair(scope, key, pair, attempt);
    }

    static async Task<EncryptionKeyAtRevision?> TrackPair(Scope scope, FenceKey key, EncryptionKeyAtRevision? pair, ReleaseAttempt attempt)
    {
        var memo = scope.Memo;
        while (true)
        {
            var snapshot = await memo.Read(key, attempt);
            attempt.Check();
            if (!memo.IsFresh(snapshot)) continue;
            if (pair is null || snapshot.Fence.Covers(pair)) return null;
            scope.Use(key, pair);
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
        readonly ConcurrentQueue<(Task Settled, long Started)> _earlyReads = new();
        readonly TimeSpan _budget = grace * 3;
        Exception? _failure;
        int _runningEarlyReads;

        public bool IsFresh(Snapshot snapshot) =>
            clock.GetElapsedTime(snapshot.Started) <= _lease && clock.GetUtcNow() - snapshot.WallStarted <= _lease;

        /// <summary>Share one overall budget across every retry and key in a validation.</summary>
        /// <param name="cancellationToken">Cancellation of the release.</param>
        /// <returns>The bounded validation attempt.</returns>
        public ReleaseAttempt BeginAttempt(CancellationToken cancellationToken) => new(clock, _budget, cancellationToken);

        public Task<Dictionary<FenceKey, Snapshot>> ReadAll(IEnumerable<FenceKey> keys, ReleaseAttempt attempt, bool refreshAll)
        {
            var distinctKeys = keys.Distinct(new FenceKeyComparer()).ToArray();
            if (refreshAll)
            {
                // Batched retries could not keep every fence fresh; align all read starts in one wave.
                foreach (var key in distinctKeys) _reads.TryRemove(key, out _);
            }

            var batches = distinctKeys.Chunk(refreshAll ? int.MaxValue : MaxConcurrentReads);
            return ReadBatches(batches, attempt);
        }

        public void BeginReading(FenceKey key)
        {
            if (_failure is not null) return;
            if (_reads.TryGetValue(key, out var known))
            {
                if (!known.Value.IsCompletedSuccessfully || IsFresh(known.Value.Result)) return;
                _reads.TryRemove(new KeyValuePair<FenceKey, Lazy<Task<Snapshot>>>(key, known));
            }

            if (Interlocked.Increment(ref _runningEarlyReads) > MaxConcurrentReads)
            {
                Interlocked.Decrement(ref _runningEarlyReads);
                return;
            }

            // A failure stays in the shared read, so the first use of the key reports it as its own read would.
            var started = clock.GetTimestamp();
            _earlyReads.Enqueue((Settle(_reads.GetOrAdd(key, static (fence, memo) => new(() => memo.ReadFresh(fence)), this).Value), started));
        }

        public async Task SettleEarlyReads()
        {
            while (_earlyReads.TryDequeue(out var read))
            {
                var remaining = _budget - clock.GetElapsedTime(read.Started);
                if (read.Settled.IsCompleted || remaining <= TimeSpan.Zero) continue;
                await read.Settled.WaitAsync(remaining, clock).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            }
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

        async Task Settle(Task<Snapshot> read)
        {
            await ((Task)read).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            Interlocked.Decrement(ref _runningEarlyReads);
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

    sealed class Scope(Memo memo, Scope? enclosing)
    {
        readonly Scope? _enclosing = enclosing;

        public Memo Memo => memo;

        public ConcurrentDictionary<(FenceKey Key, EncryptionKeyAtRevision Pair), bool> Uses { get; } = new();

        public List<(FenceKey Key, Action<EncryptionKeyErasure?> Observe)>? Observations { get; private set; }

        /// <summary>Record a use here and in every enclosing scope, so each one validates it at its own hand-off.</summary>
        /// <param name="key">The fence of the key.</param>
        /// <param name="pair">The used material.</param>
        public void Use(FenceKey key, EncryptionKeyAtRevision pair)
        {
            for (var scope = this; scope is not null; scope = scope._enclosing) scope.Uses[(key, pair)] = true;
        }

        /// <summary>Record an observation here and in every enclosing scope.</summary>
        /// <param name="key">The observed fence.</param>
        /// <param name="observe">The observation.</param>
        public void Observe(FenceKey key, Action<EncryptionKeyErasure?> observe)
        {
            for (var scope = this; scope is not null; scope = scope._enclosing) (scope.Observations ??= []).Add((key, observe));
        }
    }

    sealed class ScopeLifetime(Scope? previous) : IDisposable
    {
        public void Dispose() => _current.Value = previous;
    }
}
