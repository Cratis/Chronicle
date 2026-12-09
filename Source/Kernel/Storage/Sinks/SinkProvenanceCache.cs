// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Shares revocable observations across initialized routes with the same database ID.
/// </summary>
/// <param name="timeProvider">The monotonic clock and timer provider.</param>
/// <param name="logger">The logger for unavailable metadata and shutdown reads.</param>
[Singleton]
public sealed partial class SinkProvenanceCache(TimeProvider? timeProvider = null, ILogger<SinkProvenanceCache>? logger = null) : ISinkProvenanceCache, IDisposable, IAsyncDisposable
{
    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    readonly ILogger<SinkProvenanceCache> _logger = logger ?? NullLogger<SinkProvenanceCache>.Instance;
    readonly ConcurrentDictionary<object, Handle> _routes = new();
    readonly ConcurrentDictionary<SinkProvenanceDatabaseId, Entry> _entries = new();
    readonly SemaphoreSlim _refreshSlots = new(4, 4);
    readonly Lock _lifetime = new();
    readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ITimer? _timer;
    bool _disposed;

    /// <inheritdoc/>
    public ISinkProvenanceStorage Bind(object route, Func<ISinkProvenanceStorage> create)
    {
        lock (_lifetime)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _timer ??= _time.CreateTimer(Poll, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
            var releasable = route as SinkProvenanceRoute;
            var lifetime = releasable?.Lifetime ?? default;
            ObjectDisposedException.ThrowIf(lifetime.IsCancellationRequested || releasable?.ReleaseStarted?.Invoke() == true, this);
            if (_routes.TryGetValue(route, out var cached)) return cached;

            var handle = new Handle(this, create(), releasable);
            _routes[route] = handle;
            if (lifetime.CanBeCanceled)
            {
                handle.Registration = lifetime.UnsafeRegister(_ => RetireRoute(route, handle), null);
                handle.ThrowIfRetired();
            }
            return handle;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => BeginDisposal();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        BeginDisposal();
        await _drained.Task.ConfigureAwait(false);
    }

    void BeginDisposal()
    {
        ICollection<Entry> entries;
        ICollection<Handle> routes;
        lock (_lifetime)
        {
            if (_disposed) return;
            _disposed = true;
            entries = _entries.Values;
            routes = _routes.Values;
        }
        _timer?.Dispose();
        foreach (var entry in entries) entry.Dispose();
        foreach (var handle in routes) handle.Registration.Unregister();
        var draining = entries.Select(_ => _.InFlight).Concat(routes.Select(_ => _.InFlight)).ToArray();
        _ = DrainAndDispose(draining);
    }

    void RetireRoute(object route, Handle handle)
    {
        handle.Unregister();
        _ = RemoveRetiredRoute(route, handle);
    }

    async Task RemoveRetiredRoute(object route, Handle handle)
    {
        // Keep pending initializations visible to shutdown until they have released their refresh slot.
        await handle.InFlight.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _routes.TryRemove(KeyValuePair.Create(route, handle));
    }

    async Task DrainAndDispose(Task[] draining)
    {
        try
        {
            await Task.WhenAll(draining).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.ShutdownReadFailed(exception);
        }
        finally
        {
            _refreshSlots.Dispose();
            _drained.TrySetResult();
        }
    }

    void Poll(object? state)
    {
        foreach (var entry in _entries.Values) entry.ScheduleRefresh();
    }

    async Task<Entry> Initialize(Handle handle)
    {
        SinkProvenanceState state;
        long started;
        await _refreshSlots.WaitAsync().ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
            handle.ThrowIfRetired();
            started = _time.GetTimestamp();
            state = (await handle.Raw.ReadState().ConfigureAwait(false)).Validate();
        }
        finally
        {
            _refreshSlots.Release();
        }
        Entry entry;
        lock (_lifetime)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            entry = _entries.GetOrAdd(state.DatabaseId, static (id, owner) => new(owner, id), this);
        }
        handle.Register(entry, state, started);
        return entry;
    }

    /// <summary>
    /// Initializes a bound route and exposes it as cached provenance storage.
    /// </summary>
    /// <param name="owner">The owning cache.</param>
    /// <param name="raw">The durable metadata access.</param>
    /// <param name="route">The retirement signal, if the provider supplies one.</param>
    internal sealed class Handle(SinkProvenanceCache owner, ISinkProvenanceStorage raw, SinkProvenanceRoute? route) : ISinkProvenanceStorage
    {
        readonly Lock _gate = new();
        Task<Entry>? _entry;
        Entry? _registeredEntry;

        /// <summary>
        /// Gets the durable route behind this binding.
        /// </summary>
        internal ISinkProvenanceStorage Raw { get; } = raw;

        /// <summary>
        /// Gets whether writes and reads for this binding stopped being admitted.
        /// </summary>
        internal bool IsRetired => route is not null && (route.Lifetime.IsCancellationRequested || route.ReleaseStarted?.Invoke() == true);

        /// <summary>
        /// Gets the identity for route membership, preserving deduplication for stores without a lifetime.
        /// </summary>
        internal object StoreKey => route is null ? Raw : this;

        /// <summary>
        /// Gets or sets the callback registration for the provider's release signal.
        /// </summary>
        internal CancellationTokenRegistration Registration { get; set; }

        /// <summary>
        /// Gets the initialization work that must drain before refresh resources are disposed.
        /// </summary>
        internal Task InFlight
        {
            get
            {
                lock (_gate) return (Task?)_entry ?? Task.CompletedTask;
            }
        }

        /// <inheritdoc/>
        public async Task<SinkProvenanceState> ReadState() => await (await GetEntry()).ReadState();

        /// <inheritdoc/>
        public async Task<SinkProvenanceLease> GetLease() => (await GetEntry()).Lease;

        /// <inheritdoc/>
        public async Task<bool> IsQuarantined()
        {
            var entry = await GetEntry();
            if (entry.IsRestricted) return true;
            await entry.Ensure();
            return false;
        }

        /// <inheritdoc/>
        public async Task MarkQuarantined()
        {
            var entry = await GetEntry();
            entry.Deny();
            await Raw.MarkQuarantined();
        }

        /// <inheritdoc/>
        public async Task<SinkProvenanceState> CompleteInventory(bool restrictedEvidence)
        {
            var entry = await GetEntry();
            var started = owner._time.GetTimestamp();
            var state = (await Raw.CompleteInventory(restrictedEvidence)).Validate();
            entry.ObserveCompletion(this, state, started);
            return state;
        }

        /// <summary>
        /// Rejects access after the provider released the route.
        /// </summary>
        internal void ThrowIfRetired() => ObjectDisposedException.ThrowIf(IsRetired, this);

        /// <summary>
        /// Links the entry before registration so release either unregisters it or registration sees retirement.
        /// </summary>
        /// <param name="entry">The observed database entry.</param>
        /// <param name="state">The initial observation.</param>
        /// <param name="started">The monotonic start of the observation.</param>
        internal void Register(Entry entry, SinkProvenanceState state, long started)
        {
            Volatile.Write(ref _registeredEntry, entry);
            entry.Register(this, state, started);
        }

        /// <summary>
        /// Invalidates a registered route without taking the cache lifetime or initialization locks.
        /// </summary>
        internal void Unregister() => Volatile.Read(ref _registeredEntry)?.Unregister(this);

        Task<Entry> GetEntry()
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(Volatile.Read(ref owner._disposed), owner);
                if (_entry?.IsCompleted == true && !_entry.IsCompletedSuccessfully) _entry = null;
                ThrowIfRetired();
                return _entry ??= owner.Initialize(this);
            }
        }
    }
}
