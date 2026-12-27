// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_recording_a_durable_subscription;

public class when_saving_a_target_departure_fails : given.a_client_observer
{
    readonly for_Observer.given.faultable_observer_state_storage _storage = new();
    ConnectedClient _otherClient;
    Exception? _error;
    ObserverSubscription _afterFailure;
    ObserverDurableSubscription? _persistedAfterFailure;
    int _writesAfterUnrelatedDeparture;

    public when_saving_a_target_departure_fails() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _storage : null!;

    async Task Establish()
    {
        _otherClient = new ConnectedClient { ConnectionId = "b-connection", Version = _client.Version };
        await SubscribeClient();
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _otherClient);
        _storage.Stats.ResetCounts();
        _storage.FailNextWrite(new InvalidOperationException());
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _observer.UnsubscribeIfMatchesClient(_client.ConnectionId));
        _afterFailure = await _observer.GetSubscription();
        _persistedAfterFailure = _storage.Persisted?.DurableSubscription;
        await _observer.UnsubscribeIfMatchesClient("another-connection");
        _writesAfterUnrelatedDeparture = _storage.Stats.Writes;
        await _observer.UnsubscribeIfMatchesClient(_client.ConnectionId);
    }

    [Fact] void should_report_the_save_failure() => _error.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_keep_only_the_other_target_in_memory() => _afterFailure.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_otherClient.ConnectionId);
    [Fact] void should_keep_the_previous_targets_in_storage_until_a_write_succeeds() => _persistedAfterFailure!.Targets.Select(target => target.ConnectionId).ShouldContainOnly(_client.ConnectionId.Value, _otherClient.ConnectionId.Value);
    [Fact] void should_not_write_for_an_unrelated_departure() => _writesAfterUnrelatedDeparture.ShouldEqual(0);
    [Fact] void should_save_the_removal_when_the_departure_is_repeated() => _storage.Persisted!.DurableSubscription!.Targets.Select(target => target.ConnectionId).ShouldContainOnly(_otherClient.ConnectionId.Value);
}
