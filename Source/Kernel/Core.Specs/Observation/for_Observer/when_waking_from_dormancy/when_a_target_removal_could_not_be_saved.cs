// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_a_target_removal_could_not_be_saved : given.a_dormant_client_observer
{
    readonly for_Observer.given.faultable_observer_state_storage _faultable = new();
    ConnectedClient _otherClient;
    Exception? _error;
    IEnumerable<string> _recordedAfterFailure;
    ObserverSubscription _subscriptionAfterWake;

    public when_a_target_removal_could_not_be_saved() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    protected override Concepts.System.SemanticVersion ReleaseWhenWaking => ClusterReleaseBoundary.StoppedObserving;

    protected override ObserverState PersistedObserverState => _faultable.Persisted ?? _faultable.State;

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState) =>
        silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    protected override async Task BeforeGoingDormant()
    {
        _otherClient = new ConnectedClient { ConnectionId = "b-connection", Version = _client.Version };
        _connectedClients.GetConnectedClient(_otherClient.ConnectionId).Returns(_otherClient);
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _otherClient);
        await _silo.TimerRegistry.FireAllAsync();
        await _observer.ReceiveReminder(Observer.AlertReminderName, default);
    }

    async Task Because()
    {
        await Wake();
        _connectedClients.HasStoppedObserving(_client.ConnectionId, Arg.Any<ObserverKey>()).Returns(true);
        _faultable.FailNextWrite(new InvalidOperationException());
        _error = await Catch.Exception(() => _observer.UnsubscribeIfMatchesClient(_client.ConnectionId));
        _recordedAfterFailure = _faultable.Persisted!.DurableSubscription!.Targets.Select(target => target.ConnectionId).ToArray();

        await Wake();
        await FinishWake();
        _subscriptionAfterWake = await _observer.GetSubscription();
    }

    [Fact] void should_fail_to_save_the_removal() => _error.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_still_name_the_departed_target_in_the_record() => _recordedAfterFailure.ShouldContain(_client.ConnectionId.Value);
    [Fact] void should_hand_the_observer_only_to_the_other_target() => _subscriptionAfterWake.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_otherClient.ConnectionId);
}
