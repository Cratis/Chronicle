// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_a_standby_removal_could_not_be_saved : given.a_dormant_client_observer_with_a_standby
{
    readonly for_Observer.given.faultable_observer_state_storage _faultable = new();
    Exception? _error;
    IEnumerable<string> _recordedAfterFailure;

    public when_a_standby_removal_could_not_be_saved() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    protected override Concepts.System.SemanticVersion ReleaseWhenWaking => ClusterReleaseBoundary.StoppedObserving;

    protected override ObserverState PersistedObserverState => _faultable.Persisted ?? _faultable.State;

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState) =>
        silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    async Task Because()
    {
        await Wake();
        _connectedClients.HasStoppedObserving(_client.ConnectionId, Arg.Any<ObserverKey>()).Returns(true);
        _faultable.FailNextWrite(new InvalidOperationException());
        _error = await Catch.Exception(() => _observer.UnsubscribeIfMatchesClient(_client.ConnectionId));
        _recordedAfterFailure = (_faultable.Persisted!.DurableSubscription!.Standbys ?? []).Select(standby => standby.ConnectionId).ToArray();

        // Only the active client's connection closes. The standby stopped observing but stayed connected.
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);
        await Wake();
        await FinishWake();
    }

    [Fact] void should_fail_to_save_the_removal() => _error.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_still_name_the_departed_standby_in_the_record() => _recordedAfterFailure.ShouldContain(_client.ConnectionId.Value);
    [Fact] async Task should_not_hand_the_observer_to_the_departed_standby() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
