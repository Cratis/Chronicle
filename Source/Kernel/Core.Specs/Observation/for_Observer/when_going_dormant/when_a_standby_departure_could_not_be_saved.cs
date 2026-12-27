// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_going_dormant;

public class when_a_standby_departure_could_not_be_saved : given.a_client_observer_with_a_standby
{
    readonly for_Observer.given.faultable_observer_state_storage _storage = new();
    readonly InvalidOperationException _failure = new("storage unavailable");
    Exception? _error;

    public when_a_standby_departure_could_not_be_saved() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _storage : null!;

    async Task Because()
    {
        _storage.FailNextWrite(_failure);
        _error = await Catch.Exception(() => _observer.UnsubscribeIfMatchesClient(_client.ConnectionId));
        if (ReferenceEquals(_error, _failure))
        {
            await RunWatchdogAfter(TimeSpan.Zero);
            await RunWatchdogAfter(_dormantPeriod);
        }
    }

    [Fact] void should_report_the_failed_departure_save() => _error.ShouldEqual(_failure);
    [Fact] void should_save_the_removal_on_the_dormancy_tick() => (_storage.Persisted!.DurableSubscription!.Standbys ?? []).ShouldBeEmpty();
    [Fact] void should_release_the_observer_after_saving() => ReleaseRequests.ShouldEqual(1);
}
