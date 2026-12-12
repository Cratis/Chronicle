// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Namespaces;

/// <summary>Routes lifecycle operations without silently falling back to storage that keeps no lifecycle.</summary>
/// <param name="storage">The infrastructure storage.</param>
/// <param name="grains">The grain factory.</param>
/// <param name="options">The deployment configuration.</param>
public sealed class NamespaceIncarnations(IStorage storage, IGrainFactory grains, IOptions<ChronicleOptions> options) : INamespaceIncarnations
{
    /// <inheritdoc/>
    public bool Enabled => options.Value.Features.NamespaceIncarnations;

    /// <inheritdoc/>
    public bool SupportsLifecycle(EventStoreName eventStore) => storage.GetEventStore(eventStore) is IHaveNamespaceIncarnations;

    /// <inheritdoc/>
    public async Task<bool> IsAdmitted(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        if (storage.GetEventStore(eventStore) is not IHaveNamespaceIncarnations capability) return true;
        return NamespaceAdmission.Admits(await capability.NamespaceLifecycles.Get(@namespace));
    }

    /// <inheritdoc/>
    /// <exception cref="NamespaceIncarnationUnavailable">The provider keeps no namespace lifecycles.</exception>
    public IHaveNamespaceIncarnations GetStorage(EventStoreName eventStore) =>
        storage.GetEventStore(eventStore) as IHaveNamespaceIncarnations ?? throw new NamespaceIncarnationUnavailable(eventStore);

    /// <inheritdoc/>
    /// <remarks>
    /// A removal attempt runs in the owner's turn and unsubscribes the namespace's observers, and an observer that is
    /// subscribing waits for admission of that same namespace. Queued behind the removal, that wait would hold the
    /// observer until the attempt timed out. A name the owner would refuse is therefore refused here, before the call.
    /// </remarks>
    /// <exception cref="NamespaceClosing">A removal of the namespace is in progress.</exception>
    /// <exception cref="NamespaceRecoveryRequired">The namespace's removal requires reconciliation.</exception>
    public async Task<EventStoreNamespaceName> Ensure(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        var current = await GetStorage(eventStore).NamespaceLifecycles.Get(@namespace);
        if (current?.Status == NamespaceLifecycleStatus.Closing) throw new NamespaceClosing(current.Namespace);
        if (current?.Status == NamespaceLifecycleStatus.RecoveryRequired) throw new NamespaceRecoveryRequired(current.Namespace);
        return await Owner(eventStore, @namespace).Ensure(@namespace);
    }

    /// <inheritdoc/>
    /// <exception cref="NamespaceCannotBeRemoved">The default namespace cannot be removed.</exception>
    /// <exception cref="NamespaceIncarnationUnavailable">An unknown namespace has no lifecycle to remove.</exception>
    public Task Remove(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceIncarnationId? expectedIncarnation = default)
    {
        if (@namespace.Value.Equals(EventStoreNamespaceName.Default.Value, StringComparison.OrdinalIgnoreCase)) throw new NamespaceCannotBeRemoved(eventStore, @namespace);
        GetStorage(eventStore);
        return Owner(eventStore, @namespace).Remove(expectedIncarnation);
    }

    /// <inheritdoc/>
    public async Task<EventStoreNamespaceName?> GetCanonical(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        GetStorage(eventStore);
        var names = await storage.GetEventStore(eventStore).Namespaces.GetAll();
        var found = names.FirstOrDefault(_ => _.Name.Value.Equals(@namespace.Value, StringComparison.OrdinalIgnoreCase))?.Name;
        return found?.Value.Equals(EventStoreNamespaceName.Default.Value, StringComparison.OrdinalIgnoreCase) == true ? EventStoreNamespaceName.Default : found;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventStoreNamespaceName>> GetAll(EventStoreName eventStore)
    {
        var capability = GetStorage(eventStore);
        var result = new List<EventStoreNamespaceName>();
        foreach (var entry in await storage.GetEventStore(eventStore).Namespaces.GetAll())
        {
            var state = await capability.NamespaceLifecycles.Get(entry.Name);
            if (state is null || state.Status == NamespaceLifecycleStatus.Open) result.Add(entry.Name);
        }
        return result;
    }

    /// <inheritdoc/>
    /// <exception cref="NamespaceLifecycleChanged">The callback does not match an issued Forget checkpoint.</exception>
    public async Task ValidateForget(EventStoreName eventStore, EventStoreNamespaceName @namespace, NamespaceIncarnationId incarnation, Guid operation)
    {
        var state = await GetStorage(eventStore).NamespaceLifecycles.Get(@namespace);
        if (state is null || state.Incarnation != incarnation || state.OperationId != operation ||
            state.Status != NamespaceLifecycleStatus.Closing || state.Stage != NamespaceRemovalStage.Forget ||
            !state.AttemptInProgress || !state.DestructiveAttemptOutstanding)
        {
            throw new NamespaceLifecycleChanged(@namespace);
        }
    }

    /// <inheritdoc/>
    public Task Resume(EventStoreName eventStore, EventStoreNamespaceName @namespace, Guid operation, long revision)
    {
        GetStorage(eventStore);
        return Owner(eventStore, @namespace).Resume(operation, revision);
    }

    /// <inheritdoc/>
    public Task Reconcile(EventStoreName eventStore, EventStoreNamespaceName @namespace, Guid operation, long revision)
    {
        GetStorage(eventStore);
        return Owner(eventStore, @namespace).Reconcile(operation, revision);
    }

    /// <inheritdoc/>
    public Task Abort(EventStoreName eventStore, EventStoreNamespaceName @namespace, Guid operation, long revision)
    {
        GetStorage(eventStore);
        return Owner(eventStore, @namespace).Abort(operation, revision);
    }

    INamespaceIncarnation Owner(EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        grains.GetGrain<INamespaceIncarnation>(new NamespaceIncarnationKey(eventStore.Value, @namespace.Value).ToString());
}
