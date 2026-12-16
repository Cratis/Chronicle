// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Caches positive grain state admission decisions on a silo.</summary>
/// <param name="incarnations">The storage-backed namespace lifecycles.</param>
[Singleton]
internal sealed class NamespaceStateAdmission(INamespaceIncarnations incarnations) : INamespaceStateAdmission
{
    readonly ConcurrentDictionary<(string Store, string Namespace), Entry> _entries = new(new ScopeComparer());
    readonly Lock _updates = new();

    /// <inheritdoc/>
    public ValueTask<NamespaceIncarnationId?> Require(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        if (StringComparer.OrdinalIgnoreCase.Equals(@namespace.Value, EventStoreNamespaceName.Default.Value))
        {
            return ValueTask.FromResult<NamespaceIncarnationId?>(null);
        }

        var scope = (eventStore.Value, @namespace.Value);
        if (_entries.TryGetValue(scope, out var entry) && entry.Admitted)
        {
            return ValueTask.FromResult(entry.Incarnation);
        }

        return incarnations.SupportsLifecycle(eventStore)
            ? RequireFromStorage(eventStore, @namespace, scope)
            : ValueTask.FromResult<NamespaceIncarnationId?>(null);
    }

    /// <inheritdoc/>
    public void Evict(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        lock (_updates)
        {
            _entries.TryRemove((eventStore.Value, @namespace.Value), out _);
        }
    }

    /// <summary>Determines whether grain state access is allowed at the current checkpoint.</summary>
    /// <param name="lifecycle">The namespace's lifecycle, if it has one.</param>
    /// <returns>Whether a grain may open or modify its state.</returns>
    internal static bool AdmitsGrainState(NamespaceLifecycle? lifecycle) => lifecycle switch
    {
        null or { Status: NamespaceLifecycleStatus.Preparing or NamespaceLifecycleStatus.Open } => true,
        { Status: NamespaceLifecycleStatus.Closing or NamespaceLifecycleStatus.RecoveryRequired } =>
            lifecycle.Stage is NamespaceRemovalStage.None or NamespaceRemovalStage.CloseMarker or NamespaceRemovalStage.Forget
                or NamespaceRemovalStage.Cleanup or NamespaceRemovalStage.SettleReactions,
        _ => false
    };

    async ValueTask<NamespaceIncarnationId?> RequireFromStorage(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        (string Store, string Namespace) scope)
    {
        // The pending entry is this key's generation. Eviction removes it, so an in-flight refill cannot restore it.
        var generation = _entries.GetOrAdd(scope, static _ => new Entry(false, null));
        if (generation.Admitted) return generation.Incarnation;

        NamespaceLifecycle? lifecycle;
        try
        {
            // The resilience attempt can already hold a storage slot. Read lifecycle storage directly: a nested slot or a
            // casing grain activation that needs one could deadlock when the concurrency limit is reached. Lifecycle
            // storage keys names case-insensitively, so no casing lookup is needed (it would also read every listing).
            lifecycle = await incarnations.GetStorage(eventStore).NamespaceLifecycles.Get(@namespace);
            if (lifecycle is not null && !AdmitsGrainState(lifecycle))
            {
                if (lifecycle.Status is NamespaceLifecycleStatus.RecoveryRequired) throw new NamespaceRecoveryRequired(lifecycle.Namespace);
                throw new NamespaceClosing(lifecycle.Namespace);
            }
        }
        catch
        {
            CompleteRefill(scope, generation, null);
            throw;
        }

        CompleteRefill(scope, generation, new Entry(true, lifecycle?.Incarnation));
        return lifecycle?.Incarnation;
    }

    void CompleteRefill((string Store, string Namespace) scope, Entry generation, Entry? admitted)
    {
        lock (_updates)
        {
            if (!_entries.TryGetValue(scope, out var current) || !ReferenceEquals(current, generation)) return;
            if (admitted is null)
            {
                _entries.TryRemove(scope, out _);
            }
            else
            {
                _entries[scope] = admitted;
            }
        }
    }

    sealed record Entry(bool Admitted, NamespaceIncarnationId? Incarnation);

    sealed class ScopeComparer : IEqualityComparer<(string Store, string Namespace)>
    {
        public bool Equals((string Store, string Namespace) x, (string Store, string Namespace) y) =>
            StringComparer.Ordinal.Equals(x.Store, y.Store) && StringComparer.OrdinalIgnoreCase.Equals(x.Namespace, y.Namespace);

        public int GetHashCode((string Store, string Namespace) obj) =>
            HashCode.Combine(StringComparer.Ordinal.GetHashCode(obj.Store), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Namespace));
    }
}
