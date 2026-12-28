// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <summary>
    /// The registrations of clients whose subscription was replaced by a later client registering a different definition,
    /// oldest first: the standbys that take over when the client holding the subscription leaves.
    /// </summary>
    /// <remarks>
    /// They are part of the durable subscription (see <see cref="ObserverDurableSubscription.Standbys"/>), so an observer that
    /// holds them can be dormant and has them again when it wakes.
    /// </remarks>
    readonly List<SupersededRegistration> _supersededRegistrations = [];

    /// <summary>
    /// Gets the number of times the standbys changed, which makes the recorded durable subscription stale.
    /// </summary>
    int _supersededRegistrationsVersion;

    /// <summary>
    /// Re-runs the subscription of a target under the definition currently active, as if that client registered again.
    /// Null until a client has registered with this activation.
    /// </summary>
    ResubscribeDefinition? _resubscribe;

    static string[] ToStandbyEventTypes(IEnumerable<EventType> eventTypes) =>
        [.. eventTypes.Select(eventType => $"{eventType.Id.Value}+{eventType.Generation.Value}+{eventType.Tombstone}")];

    /// <summary>
    /// Gets the standbys of the observer as the durable subscription records them.
    /// </summary>
    /// <returns>The standbys, oldest first, or null when there are none.</returns>
    IReadOnlyList<ObserverDurableSubscriptionStandby>? DurableStandbys() =>
        _supersededRegistrations.Count == 0 ? null : [.. _supersededRegistrations.Select(registration => registration.Standby)];

    void SupersedeTargetsOtherThan(ConnectionId connectionId)
    {
        DropSupersededRegistration(connectionId);
        if (_resubscribe is not { } definition)
        {
            return;
        }

        foreach (var target in _subscription.Targets.Where(target => target.ConnectedClient!.ConnectionId != connectionId))
        {
            var connection = target.ConnectedClient!.ConnectionId;
            DropSupersededRegistration(connection);
            _supersededRegistrations.Add(new(
                connection,
                target.SiloAddress,
                () => definition.Resubscribe(target),
                new(
                    connection.Value,
                    target.SiloAddress.ToParsableString(),
                    definition.EventTypes,
                    definition.IsReplayable,
                    definition.Filters,
                    definition.PinsGenerations,
                    definition.DeliversPages)));
            _supersededRegistrationsVersion++;
        }
    }

    void DropSupersededRegistration(ConnectionId connectionId)
    {
        if (_supersededRegistrations.RemoveAll(registration => registration.ConnectionId == connectionId) > 0)
        {
            _supersededRegistrationsVersion++;
        }
    }

    void ForgetSupersededRegistrations()
    {
        if (_supersededRegistrations.Count > 0)
        {
            _supersededRegistrations.Clear();
            _supersededRegistrationsVersion++;
        }

        _resubscribe = null;
    }

    /// <summary>
    /// Takes the standbys a durable subscription names back as superseded registrations.
    /// </summary>
    /// <param name="record">The durable subscription the observer wakes from.</param>
    /// <remarks>
    /// The standbys are not validated here: a standby whose client has left is found, and skipped, when it is promoted.
    /// </remarks>
    void RestoreSupersededRegistrations(ObserverDurableSubscription record)
    {
        foreach (var standby in record.Standbys ?? [])
        {
            RestoreSupersededRegistration(record.Kind, standby, heldObserver: false);
        }
    }

    /// <summary>
    /// Takes the clients a durable subscription names as its targets back as the first to be offered the observer.
    /// </summary>
    /// <param name="record">The durable subscription the observer wakes from.</param>
    /// <remarks>
    /// They held the observer when it was recorded, so one that is connected again when the observer is handed over goes before
    /// the standbys. Promotion takes from the end, so they are added last. When there are several, one of them takes over and the
    /// others join it again through their own restoration, as they do when there are no standbys. A client that has not come back
    /// is skipped like any other. Without standbys nobody is owed the observer, so nothing is added.
    /// </remarks>
    void OfferToRecordedTargetsFirst(ObserverDurableSubscription record)
    {
        if (_supersededRegistrations.Count == 0)
        {
            return;
        }

        foreach (var target in record.Targets)
        {
            RestoreSupersededRegistration(
                record.Kind,
                new(
                    target.ConnectionId,
                    target.Silo,
                    ToStandbyEventTypes(Definition.EventTypes),
                    Definition.IsReplayable,
                    record.Filters,
                    Definition.GenerationDelivery == EventGenerationDelivery.Pinned,
                    record.DeliversPages),
                heldObserver: true);
        }
    }

    void RestoreSupersededRegistration(ObserverSubscriptionKind kind, ObserverDurableSubscriptionStandby standby, bool heldObserver)
    {
        var registration = kind switch
        {
            ObserverSubscriptionKind.ClientReactor when standby.DeliversPages => RegistrationOf<IReactorPageObserverSubscriber>(standby),
            ObserverSubscriptionKind.ClientReactor => RegistrationOf<IReactorObserverSubscriber>(standby),
            ObserverSubscriptionKind.ClientReducer when standby.DeliversPages => RegistrationOf<IReducerPageObserverSubscriber>(standby),
            ObserverSubscriptionKind.ClientReducer => RegistrationOf<IReducerObserverSubscriber>(standby),
            _ => null
        };

        if (registration is not null && !IsKnownClient(registration.ConnectionId))
        {
            _supersededRegistrations.Add(registration with { HeldObserver = heldObserver });
            _supersededRegistrationsVersion++;
        }
    }

    SupersededRegistration RegistrationOf<TObserverSubscriber>(ObserverDurableSubscriptionStandby standby)
        where TObserverSubscriber : IObserverSubscriber
    {
        var connectionId = new ConnectionId(standby.ConnectionId);
        var silo = SiloAddress.FromParsableString(standby.Silo);
        return new(
            connectionId,
            silo,
            async () =>
            {
                var owner = await ConnectedClientsLocator.Find(GrainFactory, silo, connectionId)
                    ?? throw new InvalidOperationException($"The client {connectionId} of a standby registration is not connected.");
                var connectedClient = await owner.GetConnectedClient(connectionId);
                await SubscribeToEventTypes<TObserverSubscriber>(
                    observerDefinition.State.Type,
                    standby.EventTypes.Select(EventType.Parse).ToArray(),
                    silo,
                    connectedClient,
                    standby.IsReplayable,
                    standby.Filters?.ToObserverFilters(),
                    reactivateRetired: false,
                    automatic: true,
                    generationDelivery: standby.PinsGenerations ? EventGenerationDelivery.Pinned : EventGenerationDelivery.Compatibility);
            },
            standby);
    }

    ResubscribeDefinition CreateResubscribeDefinition<TObserverSubscriber>(
        ObserverType observerType,
        IEnumerable<EventType> eventTypes,
        bool isReplayable,
        ObserverFilters? filters,
        EventGenerationDelivery generationDelivery)
        where TObserverSubscriber : IObserverSubscriber
    {
        var types = eventTypes.ToArray();
        return new(
            existing => SubscribeToEventTypes<TObserverSubscriber>(
                observerType,
                types,
                existing.SiloAddress,
                existing.ConnectedClient,
                isReplayable,
                filters,
                reactivateRetired: false,
                automatic: true,
                generationDelivery: generationDelivery),
            ToStandbyEventTypes(types),
            isReplayable,
            ObserverDurableSubscriptionFilters.From(filters),
            generationDelivery == EventGenerationDelivery.Pinned,
            typeof(TObserverSubscriber).IsAssignableTo(typeof(IObserverPageSubscriber)) || typeof(TObserverSubscriber).IsAssignableTo(typeof(IObserverPartitionPageSubscriber)));
    }

    /// <summary>
    /// Hands the observer to the most recently superseded client that is still connected, or unsubscribes when there is none.
    /// </summary>
    /// <remarks>
    /// The promotion is kernel-initiated: it subscribes automatically, so it neither ends a quarantine nor reactivates a retired observer.
    /// Entries of clients that are no longer connected are dropped on the way.
    /// </remarks>
    /// <returns>Awaitable task.</returns>
    async Task PromoteSupersededRegistrationOrUnsubscribe()
    {
        while (_supersededRegistrations.Count > 0)
        {
            var candidate = _supersededRegistrations[^1];
            _supersededRegistrations.RemoveAt(_supersededRegistrations.Count - 1);
            _supersededRegistrationsVersion++;

            if (await ConnectedClientsLocator.Find(GrainFactory, candidate.SiloAddress, candidate.ConnectionId) is null)
            {
                logger.SupersededClientDisconnected(candidate.ConnectionId);
                continue;
            }

            if (await HasStoppedObserving(candidate.SiloAddress, candidate.ConnectionId))
            {
                logger.SupersededClientStoppedObserving(candidate.ConnectionId);
                continue;
            }

            logger.PromotingSupersededClient(candidate.ConnectionId);
            if (candidate.HeldObserver)
            {
                // The others held the same subscription. Left here they would count as known, and never be restored next to this one.
                _supersededRegistrations.RemoveAll(registration => registration.HeldObserver);
            }

            // The active client has left, so it must not take part in the subscription that replaces its own.
            _subscription = _subscription with { Targets = [] };
            try
            {
                await candidate.Resubscribe();
            }
            catch (Exception ex)
            {
                // A candidate that cannot take over must not strand the observer: try the next one, then give up.
                logger.PromotingSupersededClientFailed(candidate.ConnectionId, ex);
                continue;
            }

            // A subscription that was not applied (a retired observer, for instance) still points at the departed client.
            if (_subscription.Targets.Any(target => target.ConnectedClient?.ConnectionId == candidate.ConnectionId))
            {
                return;
            }
        }

        await Unsubscribe();
    }

    /// <summary>
    /// Asks whether a client's stream for this observer has ended while the client stayed connected.
    /// </summary>
    /// <param name="silo">The <see cref="SiloAddress"/> the client was subscribed from.</param>
    /// <param name="connectionId">The connection of the client.</param>
    /// <returns>True only when every active silo says so. A cluster that cannot all answer, or a question that fails, says false.</returns>
    /// <remarks>
    /// The recorded silo is asked first, so a client that still observes there costs one call. It is not proof on its own:
    /// a replacement stream of the connection can be on another silo without having been recorded.
    /// </remarks>
    async Task<bool> HasStoppedObserving(SiloAddress silo, ConnectionId connectionId)
    {
        if (!StoppedObservingFloor.IsReached(clusterReleases))
        {
            return false;
        }

        try
        {
            if (!await GrainFactory.GetObserverStreams(silo).HasStoppedObserving(connectionId, _observerKey))
            {
                return false;
            }

            var hosts = await GrainFactory.GetGrain<IManagementGrain>(0).GetHosts(onlyActive: true);
            foreach (var other in hosts.Keys.Where(other => !other.Equals(silo)))
            {
                if (!await GrainFactory.GetObserverStreams(other).HasStoppedObserving(connectionId, _observerKey))
                {
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            logger.AskingWhetherClientStoppedObservingFailed(ex, connectionId);
            return false;
        }
    }

    sealed record SupersededRegistration(ConnectionId ConnectionId, SiloAddress SiloAddress, Func<Task> Resubscribe, ObserverDurableSubscriptionStandby Standby, bool HeldObserver = false);

    sealed record ResubscribeDefinition(
        Func<ObserverSubscriberTarget, Task> Resubscribe,
        IReadOnlyList<string> EventTypes,
        bool IsReplayable,
        ObserverDurableSubscriptionFilters? Filters,
        bool PinsGenerations,
        bool DeliversPages);
}
