// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The client that held the subscription still looks connected when the observer wakes, but its first delivery finds it gone. The
/// standby takes over after the activation, and storage names it until then.
/// </summary>
public class when_the_client_turns_out_to_be_gone_during_the_resume : given.a_dormant_client_observer_with_a_standby
{
    ObserverState _whileActivating;
    bool _subscribedWhileActivating;
    int _deliveriesToTheDepartedClient;
    ObserverSubscription _subscription;

    static AppendedEvent ActiveEventAt(ulong sequenceNumber) =>
        AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(active_event_type, sequenceNumber) with
        {
            Context = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(active_event_type, sequenceNumber).Context with { EventSourceId = "partition" }
        };

    protected override ObserverSubscriberResult ResultOf(AppendedEvent[] events) => ObserverSubscriberResult.Disconnected();

    void Establish() => Append(ActiveEventAt(0), ActiveEventAt(1));

    async Task Because()
    {
        await Wake();
        _whileActivating = _stateStorage.State;
        _subscribedWhileActivating = await _observer.IsSubscribed();
        _deliveriesToTheDepartedClient = _delivered.Count;
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_have_tried_the_departed_client_once() => _deliveriesToTheDepartedClient.ShouldEqual(1);
    [Fact] void should_not_hand_over_inside_the_activation() => _subscribedWhileActivating.ShouldBeFalse();
    [Fact] void should_keep_the_standby_in_storage_inside_the_activation() => (_whileActivating.DurableSubscription?.Standbys ?? []).ShouldNotBeEmpty();
    [Fact] void should_leave_no_partition_in_flight() => _whileActivating.InFlightPartitions.ShouldBeEmpty();
    [Fact] void should_not_move_the_cursor() => _whileActivating.NextEventSequenceNumber.Value.ShouldEqual(0UL);
    [Fact] void should_target_the_standby() => _subscription.Targets.Select(_ => _.ConnectedClient!.ConnectionId).ShouldContainOnly(_client.ConnectionId);
}
