// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation.Supervisors;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    readonly HashSet<ConnectionId> _pendingClientDepartures = [];
    DurableSubscriptionMode _durableSubscriptionMode = DurableSubscriptionMode.Off;
    DurableSubscriptionStance _durableSubscriptionStance = DurableSubscriptionStance.Preserve;
    ObserverSubscription? _durableSubscriptionSource;
    ObserverDurableSubscription? _durableSubscriptionRecorded;
    ObserverDurableSubscription? _preservedSubscriptionAfterDeparture;
    int _durableSubscriptionRecordedVersion;
    Guid _durableSubscriptionLifecycleId;
    bool _forgottenDurableSubscriptionIsPending;
    long _clientDepartureVersion;
    ObserverDurableSubscription? _sharedBinding;

    /// <summary>
    /// What the next state write does with the durable subscription of the observer's state.
    /// </summary>
    enum DurableSubscriptionStance
    {
        /// <summary>Leave what the state holds, which is what storage held when the activation read it.</summary>
        Preserve = 0,

        /// <summary>Record the subscription the activation currently holds.</summary>
        Record = 1,

        /// <summary>Record none: the observer unsubscribed or this activation is leaving without a subscription.</summary>
        Clear = 2
    }

    /// <summary>
    /// Gets the durable subscription the next state write persists, as decision 0034 point 1 describes it.
    /// </summary>
    /// <returns>The durable subscription, or null for none.</returns>
    /// <remarks>
    /// A (re)subscription installs and stamps the record; removals are saved without restamping it. An activation
    /// that has not subscribed keeps what it read, except for clients it removed while waiting for a promotion. The
    /// recorded value is cached against the live subscription, which is an immutable record replaced on every change,
    /// and against the standbys it records, which change in place.
    /// </remarks>
    ObserverDurableSubscription? DurableSubscriptionToWrite()
    {
        if (_durableSubscriptionMode == DurableSubscriptionMode.Off)
        {
            return null;
        }

        switch (_durableSubscriptionStance)
        {
            case DurableSubscriptionStance.Record:
                if (!ReferenceEquals(_durableSubscriptionSource, _subscription) || _durableSubscriptionRecordedVersion != _supersededRegistrationsVersion)
                {
                    _durableSubscriptionSource = _subscription;
                    _durableSubscriptionRecordedVersion = _supersededRegistrationsVersion;
                    var durable = _subscription.ToDurable() is { } current ? current with { AlertLifecycleId = _durableSubscriptionLifecycleId } : null;
                    _durableSubscriptionRecorded = durable is not null && DurableStandbys() is { } standbys
                        ? durable with { Standbys = standbys }
                        : durable;
                }

                return _durableSubscriptionRecorded;
            case DurableSubscriptionStance.Clear:
                return StaleRecordToKeep;
            default:
                return _preservedSubscriptionAfterDeparture ?? State.DurableSubscription;
        }
    }

    static ObserverDurableSubscription? WithoutDepartedClient(ObserverDurableSubscription? record, ConnectionId connectionId)
    {
        if (record is null)
        {
            return null;
        }

        var connection = connectionId.Value;
        if (record.Targets.Any(target => target.ConnectionId == connection))
        {
            record = record with { Targets = [.. record.Targets.Where(target => target.ConnectionId != connection)] };
        }

        if (record.Standbys is { } standbys && standbys.Any(standby => standby.ConnectionId == connection))
        {
            var remaining = standbys.Where(standby => standby.ConnectionId != connection).ToArray();
            record = record with { Standbys = remaining.Length == 0 ? null : remaining };
        }

        return record;
    }

    async Task PersistClientDeparture(ConnectionId connectionId, bool removed)
    {
        if (removed)
        {
            TrackClientDeparture(connectionId);
        }

        if (_pendingClientDepartures.Contains(connectionId))
        {
            await WriteStateAsync();
        }
    }

    void TrackClientDeparture(ConnectionId connectionId)
    {
        // Keep the last-seen protection, but not the departed client if this record is written later.
        _staleRecord = WithoutDepartedClient(_staleRecord, connectionId);
        if (_durableSubscriptionStance == DurableSubscriptionStance.Preserve)
        {
            // A transition may later return the old state; keep the edited record as the source for writes.
            _preservedSubscriptionAfterDeparture = WithoutDepartedClient(
                _preservedSubscriptionAfterDeparture ?? State.DurableSubscription,
                connectionId);
        }

        _pendingClientDepartures.Add(connectionId);
        _clientDepartureVersion++;
    }

    void ConfigureDurableSubscriptions(DurableSubscriptionMode mode) => _durableSubscriptionMode = mode;

    /// <summary>
    /// Tells the supervisor of the observer which connection serves it in this namespace, once the record of it changed.
    /// </summary>
    /// <remarks>
    /// The binding is a hint the supervisor holds in memory, so the call is not awaited and a failure costs nothing: an
    /// instance without a binding resumes from its own record, or waits for its client to register again.
    /// </remarks>
    void ShareBindingWithSupervisor()
    {
        var binding = State.DurableSubscription;
        if (ReferenceEquals(binding, _sharedBinding))
        {
            return;
        }

        _sharedBinding = binding;
        try
        {
            var observerSupervisor = GrainFactory.GetGrain<IObserverSupervisor>(new ObserverSupervisorKey(_observerKey.EventStore, _observerKey.ObserverId).ToString());
            var call = binding is null ? observerSupervisor.Unbind(_observerKey.Namespace) : observerSupervisor.Bind(_observerKey.Namespace, binding);
            call?.Ignore();
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            logger.SharingBindingFailed(exception);
        }
    }

    /// <summary>
    /// Gets the binding the supervisor holds for this namespace, when the observer has no record of its own.
    /// </summary>
    /// <returns>The binding, or null when there is none or the supervisor cannot be asked.</returns>
    async Task<ObserverDurableSubscription?> BindingFromSupervisor()
    {
        try
        {
            var observerSupervisor = GrainFactory.GetGrain<IObserverSupervisor>(new ObserverSupervisorKey(_observerKey.EventStore, _observerKey.ObserverId).ToString());
            return await (observerSupervisor.GetBinding(_observerKey.Namespace) ?? Task.FromResult<ObserverDurableSubscription?>(null));
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            logger.SharingBindingFailed(exception);
            return null;
        }
    }

    /// <summary>
    /// Gets whether the subscription the activation holds is the one that was accepted last.
    /// </summary>
    /// <remarks>
    /// The lifecycle is renewed before the subscription it belongs to is installed. When that installation fails, the activation
    /// keeps the subscription from before, which must then not be recorded as the latest. An empty stamp is from a state that
    /// had no lifecycle when the subscription was restored.
    /// </remarks>
    bool HoldsLatestSubscription => _durableSubscriptionLifecycleId == Guid.Empty || _durableSubscriptionLifecycleId == _alertLifecycleId;

    /// <summary>
    /// Makes the next state writes record the subscription the activation just installed, stamped with the current lifecycle.
    /// </summary>
    /// <remarks>
    /// Only called where a subscription is installed. Neither a state write nor <see cref="RefreshDurableSubscriptionRecord"/>
    /// may renew the stamp, because both can run while the lifecycle already belongs to a later subscription.
    /// </remarks>
    void RecordDurableSubscription()
    {
        if (_durableSubscriptionLifecycleId != _alertLifecycleId)
        {
            _durableSubscriptionLifecycleId = _alertLifecycleId;
            _durableSubscriptionSource = null;
        }

        KeepRecordingDurableSubscription();
    }

    /// <summary>
    /// Makes the next state writes record the subscription the activation still holds, with the stamp it was installed with.
    /// </summary>
    void RefreshDurableSubscriptionRecord()
    {
        if (_durableSubscriptionLifecycleId == Guid.Empty)
        {
            RecordDurableSubscription();
            return;
        }

        KeepRecordingDurableSubscription();
    }

    void KeepRecordingDurableSubscription()
    {
        _durableSubscriptionStance = DurableSubscriptionStance.Record;
        _preservedSubscriptionAfterDeparture = null;
        _forgottenDurableSubscriptionIsPending = false;
        AbandonStaleRecord();
    }

    /// <summary>
    /// Stops recording a subscription and drops the one in the state, to be persisted by the next state write.
    /// </summary>
    /// <remarks>
    /// A stale record that storage must keep for now loses its standbys: they are given up with the subscription.
    /// </remarks>
    void ForgetDurableSubscription()
    {
        _durableSubscriptionStance = DurableSubscriptionStance.Clear;
        _preservedSubscriptionAfterDeparture = null;
        _durableSubscriptionSource = null;
        _durableSubscriptionRecorded = null;
        if (_staleRecord?.Standbys is not null)
        {
            _staleRecord = _staleRecord with { Standbys = null };
        }

        if (State.DurableSubscription is null)
        {
            return;
        }

        State = State with { DurableSubscription = null };
        _forgottenDurableSubscriptionIsPending = true;
    }

    /// <summary>
    /// Persists the dropped durable subscription when the transition that followed it wrote nothing.
    /// </summary>
    /// <returns>A task that completes when the state is written, or at once when nothing is pending.</returns>
    async Task PersistForgottenDurableSubscription()
    {
        if (_forgottenDurableSubscriptionIsPending)
        {
            await WriteStateAsync();
        }
    }
}
