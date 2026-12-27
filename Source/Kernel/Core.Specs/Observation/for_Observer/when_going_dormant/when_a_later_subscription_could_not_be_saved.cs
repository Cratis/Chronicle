// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_going_dormant;

/// <summary>
/// The lifecycle is renewed for the later subscription, but the save fails before that subscription is installed, so the
/// observer still holds the earlier one.
/// </summary>
public class when_a_later_subscription_could_not_be_saved : given.a_subscribed_client_observer
{
    readonly for_Observer.given.faultable_observer_state_storage _faultable = new();
    Guid _earlierLifecycle;
    Exception _error;

    public when_a_later_subscription_could_not_be_saved() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    async Task Because()
    {
        _earlierLifecycle = _faultable.State.AlertLifecycleId;
        _faultable.FailNextWrite(new InvalidOperationException("storage unavailable"));
        _error = await Catch.Exception(() => _observer.SubscribeToAllEvents<IReactorObserverSubscriber>(ObserverType.Reactor, SiloAddress.Zero, _client));
        await RunWatchdogAfter(TimeSpan.Zero);
        await RunWatchdogAfter(_dormantPeriod);
    }

    [Fact] void should_fail_the_later_subscription() => _error.ShouldNotBeNull();
    [Fact] void should_have_renewed_the_lifecycle() => _faultable.State.AlertLifecycleId.ShouldNotEqual(_earlierLifecycle);
    [Fact] void should_not_stamp_the_earlier_subscription_as_the_latest() => _faultable.State.DurableSubscription!.AlertLifecycleId.ShouldEqual(_earlierLifecycle);
    [Fact] void should_not_release() => ReleaseRequests.ShouldEqual(0);
}
