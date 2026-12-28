// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation.Reducers;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents an implementation of <see cref="IObserverRemover"/>.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for reaching observer and manager grains.</param>
/// <param name="storage">The <see cref="IStorage"/> for deleting the observer's records.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <param name="definitionsCacheClient">The <see cref="IObserverDefinitionsCacheClient"/> that tells every silo a definition was deleted.</param>
/// <remarks>
/// Removal is deliberately store-wide rather than per namespace. Observer, projection and reducer definitions are
/// store-level records shared by every namespace. The guard is evaluated in every namespace before sequential,
/// nontransactional cleanup. A later failure does not restore earlier namespaces or undo committed retirement.
/// Explicit removal deletes the reducer definition last; unseen removal keeps it. Concurrent registration is not
/// fenced across namespaces or shared-definition cleanup. Both removal and registration check for a missing definition
/// after their respective operations. If a changed definition is saved between removal's check and write-back, removal
/// can restore the old version; the next registration corrects it. If that check fails, the definition is put back and
/// the removal fails, so that it can be repeated. A process that stops between the delete and the check, or storage that
/// also fails the write-back, can leave a client that has just subscribed without a definition until it registers again.
/// The check only covers the event sequence the observer was removed from.
/// </remarks>
public class ObserverRemover(
    IGrainFactory grainFactory,
    IStorage storage,
    ILogger<ObserverRemover> logger,
    IObserverDefinitionsCacheClient definitionsCacheClient) : IObserverRemover
{
    /// <inheritdoc/>
    public Task<ObserverRemovalResult> Remove(EventStoreName eventStore, ObserverId observerId, EventSequenceId eventSequenceId) =>
        Remove(eventStore, observerId, eventSequenceId, removeReducerDefinition: true);

    /// <inheritdoc/>
    public Task<ObserverRemovalResult> RemoveUnseen(EventStoreName eventStore, ObserverId observerId, EventSequenceId eventSequenceId) =>
        Remove(eventStore, observerId, eventSequenceId, removeReducerDefinition: false);

    async Task<ObserverRemovalResult> Remove(
        EventStoreName eventStore,
        ObserverId observerId,
        EventSequenceId eventSequenceId,
        bool removeReducerDefinition)
    {
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var namespaces = (await grainFactory.GetGrain<INamespaces>(eventStore).GetAll()).ToArray();

        // Projection subscriptions are kernel-owned even for client-declared definitions. Their
        // liveness guard and teardown belong to the manager turn that also serializes registration.
        var projectionId = (ProjectionId)observerId.Value;
        if (await eventStoreStorage.Projections.Has(projectionId))
        {
            return await grainFactory.GetGrain<IProjectionsManager>(eventStore).Remove(projectionId);
        }

        var isRegistered = await eventStoreStorage.Observers.Has(observerId);
        ReducerId reducerId = observerId.Value;
        ReducerDefinition? reducer = null;
        if (removeReducerDefinition && await eventStoreStorage.Reducers.Has(reducerId))
        {
            reducer = await eventStoreStorage.Reducers.Get(reducerId);
        }

        if (!isRegistered)
        {
            if (reducer is null && !await HasStateInAnyNamespace(eventStore, observerId, namespaces))
            {
                return ObserverRemovalResult.NotFound;
            }

            if (reducer is not null && reducer.EventSequenceId != EventSequenceId.Unspecified && !string.IsNullOrEmpty(reducer.EventSequenceId.Value))
            {
                eventSequenceId = reducer.EventSequenceId;
            }
        }

        var guardResult = await EvaluateGuard(eventStore, observerId, eventSequenceId, namespaces);
        if (guardResult.Outcome != ObserverRemovalOutcome.Removed)
        {
            logger.RefusingObserverRemoval(observerId, guardResult.Outcome, guardResult.BlockingNamespace);
            return guardResult;
        }

        logger.RemovingObserver(observerId, eventStore);

        foreach (var @namespace in namespaces)
        {
            await grainFactory.GetGrain<IObserver>(new ObserverKey(observerId, eventStore, @namespace, eventSequenceId)).Remove();
        }

        await eventStoreStorage.Observers.Delete(observerId);
        await definitionsCacheClient.Invalidate(eventStore, observerId);

        if (reducer is not null)
        {
            await DeleteReducerDefinition(eventStoreStorage.Reducers, reducer, eventStore, observerId, eventSequenceId, namespaces);
        }

        logger.RemovedObserver(observerId, eventStore);
        return ObserverRemovalResult.Removed;
    }

    async Task DeleteReducerDefinition(
        IReducerDefinitionsStorage reducers,
        ReducerDefinition definition,
        EventStoreName eventStore,
        ObserverId observerId,
        EventSequenceId eventSequenceId,
        EventStoreNamespaceName[] namespaces)
    {
        await reducers.Delete(definition.Identifier);

        // A subscription can start after the guard. Registration also checks for the definition after subscribing.
        try
        {
            foreach (var @namespace in namespaces)
            {
                var observer = grainFactory.GetGrain<IObserver>(new ObserverKey(observerId, eventStore, @namespace, eventSequenceId));
                if (!await observer.IsSubscribed())
                {
                    continue;
                }

                if (!await reducers.Has(definition.Identifier))
                {
                    await reducers.Save(definition);
                    logger.RestoredReducerDefinitionAfterRemoval(observerId, eventStore, @namespace);
                }

                return;
            }
        }
        catch (Exception)
        {
            // It is unknown whether a client subscribed, so keep the definition. Removing the observer again deletes it.
            if (!await reducers.Has(definition.Identifier))
            {
                await reducers.Save(definition);
            }

            throw;
        }
    }

    async Task<bool> HasStateInAnyNamespace(EventStoreName eventStore, ObserverId observerId, IEnumerable<EventStoreNamespaceName> namespaces)
    {
        foreach (var @namespace in namespaces)
        {
            var state = await storage.GetEventStore(eventStore).GetNamespace(@namespace).Observers.Get(observerId);
            if (state.Identifier == observerId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Decides whether the observer may be removed.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the observer belongs to.</param>
    /// <param name="observerId">The <see cref="ObserverId"/> of the observer.</param>
    /// <param name="eventSequenceId">The <see cref="EventSequenceId"/> the observer observes.</param>
    /// <param name="namespaces">Every namespace in the event store.</param>
    /// <returns>An <see cref="ObserverRemovalResult"/> that is <see cref="ObserverRemovalResult.Removed"/> when the guard passes.</returns>
    /// <remarks>
    /// Two separate questions, and both have to be asked. The running state says whether the observer is doing work;
    /// the subscription says whether a client is still reporting it, which is the real signal that its declaring code
    /// still exists. An observer can read as Disconnected in its stored state while a client has just resubscribed to
    /// it, so the stored state alone would let a live observer be torn out from under a running application.
    /// </remarks>
    async Task<ObserverRemovalResult> EvaluateGuard(
        EventStoreName eventStore,
        ObserverId observerId,
        EventSequenceId eventSequenceId,
        IEnumerable<EventStoreNamespaceName> namespaces)
    {
        foreach (var @namespace in namespaces)
        {
            var observer = grainFactory.GetGrain<IObserver>(new ObserverKey(observerId, eventStore, @namespace, eventSequenceId));

            if (await observer.IsSubscribed())
            {
                return ObserverRemovalResult.Subscribed(@namespace);
            }

            var state = await observer.GetState();
            if (state.RunningState == ObserverRunningState.Active)
            {
                return ObserverRemovalResult.Active(@namespace);
            }
        }

        return ObserverRemovalResult.Removed;
    }
}
