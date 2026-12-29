// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.DependencyInjection;
using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Coordinates storage-wide inventory before admitting any physical read-model database.
/// </summary>
/// <param name="storage">The authoritative definition and sink storage.</param>
/// <param name="logger">The logger that records why an inventory or a read check could not establish eligibility.</param>
[Singleton]
public class ReadModelSinkProvenance(IStorage storage, ILogger<ReadModelSinkProvenance>? logger = null) : IReadModelSinkProvenance
{
    readonly Lock _gate = new();
    Task _pending = Task.CompletedTask;
    SharedInventory? _waiting;

    /// <inheritdoc/>
    /// <exception cref="RpcException">Inventory could not establish database eligibility.</exception>
    public Task Preserve(EventStoreName eventStore)
    {
        lock (_gate)
        {
            // An inventory that has not started reads everything committed before this call, so joining it is as strong as
            // running another. One that has started is never joined: it may already have passed what this caller committed.
            if (_waiting is { } waiting)
            {
                waiting.EventStores.Add(eventStore);
                return waiting.Completion;
            }

            var inventory = new SharedInventory(eventStore);
            _waiting = inventory;
            return inventory.Completion = _pending = RunAfter(_pending, () => RunShared(inventory));
        }
    }

    /// <inheritdoc/>
    /// <exception cref="RpcException">The database cannot authorize the requested read.</exception>
    public Task EnsureReadable(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition definition) =>
        EnsureReadable(eventStore, @namespace, definition, pass: null);

    /// <summary>
    /// Creates a sequential batch check that can reuse physical database admissions within that batch only.
    /// </summary>
    /// <param name="eventStore">The event store the batch targets.</param>
    /// <returns>The check to use for each destination of the batch.</returns>
    internal Func<EventStoreNamespaceName, ReadModelDefinition, Task> BeginReadabilityPass(EventStoreName eventStore)
    {
        var pass = new ReadabilityPass();
        return (@namespace, definition) => EnsureReadable(eventStore, @namespace, definition, pass);
    }

    static RpcException Unavailable() => new(new Status(StatusCode.PermissionDenied, SystemStoreAccess.Refused));

    static async Task RunAfter(Task previous, Func<Task> operation)
    {
        // Observe each failure at its caller, without poisoning later cold admission attempts.
        await previous.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        await operation();
    }

    async Task EnsureReadable(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition definition, ReadabilityPass? pass)
    {
        // The System store holds the kernel's own read models. Access to it is already limited to administrators, and
        // legacy producer evidence from other event stores in a shared database must not refuse the kernel's own startup.
        if (SystemStoreAccess.IsSystem(eventStore)) return;

        if (SinkProvenanceExemptions.IsNonDatabase(definition.Sink.Type))
        {
            // The external service is the storage, which the pipelines that write it, and registration, have to be admitted for.
            // Public reads of it are refused where they are served (ReadModelPublicReadGuard), never here.
            if (definition.Sink.Type == WellKnownSinkTypes.ExternalService) return;
            if (!SinkProvenanceExemptions.AllowsPublicReads(definition.Sink.Type)) throw Unavailable();
            return;
        }

        try
        {
            var provenance = storage.GetEventStore(eventStore).GetNamespace(@namespace).Sinks.GetProvenance(definition);
            if (pass?.ContainsRoute(provenance) is true) return;

            var initial = (await provenance.ReadState()).Validate();
            if (pass?.TryReuseAdmission(provenance, initial) is true) return;
            if (!initial.IsComplete) await InventoryDestination(eventStore, @namespace, definition);

            var state = (await provenance.ReadState()).Validate();
            var quarantined = await provenance.IsQuarantined();
            if (!state.IsComplete || state.Restricted || quarantined)
            {
                logger?.ReadRefused(eventStore, @namespace, state.IsComplete, state.Restricted, quarantined);
                throw Unavailable();
            }

            pass?.Admit(provenance, state.DatabaseId);
        }
        catch (Exception exception) when (exception is not RpcException)
        {
            logger?.ReadEligibilityUnavailable(eventStore, @namespace, exception);
            throw Unavailable();
        }
    }

    Task InventoryDestination(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition definition)
    {
        lock (_gate)
        {
            // A later caller must not join an inventory ahead of this check: it could complete the database through another
            // event store before the evidence of the namespace requested here has been gathered.
            _waiting = null;
            return _pending = RunAfter(_pending, () => RefuseOnFailure([eventStore], async () =>
            {
                if ((await storage.GetEventStore(eventStore).GetNamespace(@namespace).Sinks.GetProvenance(definition).ReadState()).Validate().IsComplete)
                {
                    return;
                }

                await new ReadModelProvenance(storage).Inventory([eventStore], @namespace, definition);
            }));
        }
    }

    Task RunShared(SharedInventory inventory)
    {
        EventStoreName[] eventStores;
        lock (_gate)
        {
            // Closed before the first read, so no caller can join once anything has been observed.
            if (ReferenceEquals(_waiting, inventory)) _waiting = null;
            eventStores = [.. inventory.EventStores];
        }

        return RefuseOnFailure(eventStores, () => new ReadModelProvenance(storage).Inventory(eventStores));
    }

    async Task RefuseOnFailure(EventStoreName[] eventStores, Func<Task> inventory)
    {
        try
        {
            await inventory();
        }
        catch (Exception exception) when (exception is not RpcException)
        {
            // The callers only see a refusal that reads like an access error; the cause has to be recorded here or it is lost.
            foreach (var eventStore in eventStores)
            {
                logger?.InventoryUnavailable(eventStore, exception);
            }

            throw Unavailable();
        }
    }

    sealed class SharedInventory(EventStoreName eventStore)
    {
        /// <summary>
        /// Gets the event stores the waiting callers asked for.
        /// </summary>
        internal HashSet<EventStoreName> EventStores { get; } = [eventStore];

        /// <summary>
        /// Gets or sets the outcome every waiting caller shares.
        /// </summary>
        internal Task Completion { get; set; } = Task.CompletedTask;
    }

    sealed class ReadabilityPass
    {
        readonly HashSet<SinkProvenanceDatabaseId> _databases = [];
        readonly HashSet<ISinkProvenanceStorage> _routes = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Checks whether this exact bound handle has already been admitted without fetching its identity again.
        /// </summary>
        /// <param name="route">The bound provenance handle.</param>
        /// <returns>Whether the handle was admitted during this pass.</returns>
        internal bool ContainsRoute(ISinkProvenanceStorage route) => _routes.Contains(route);

        internal bool TryReuseAdmission(ISinkProvenanceStorage route, SinkProvenanceState state) =>
            state.IsComplete && !state.Restricted && _databases.Contains(state.DatabaseId) && _routes.Add(route);

        internal void Admit(ISinkProvenanceStorage route, SinkProvenanceDatabaseId databaseId)
        {
            _databases.Add(databaseId);
            _routes.Add(route);
        }
    }
}
