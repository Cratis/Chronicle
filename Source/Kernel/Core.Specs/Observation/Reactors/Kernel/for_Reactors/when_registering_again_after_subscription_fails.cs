// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reactors.Kernel.for_Reactors;

public class when_registering_again_after_subscription_fails : given.registrations
{
    readonly Exception _subscriptionFailure = new InvalidOperationException();
    Exception? _firstFailure;

    void Establish() => _observer.Subscribe<IReactorObserverSubscriber<TenantReactor>>(ObserverType.Reactor, Arg.Any<EventTypeSet>(), _localSilo, null, false)
        .Returns(Task.FromException(_subscriptionFailure), Task.CompletedTask);

    async Task Because()
    {
        _firstFailure = await Catch.Exception(() => _reactors.DiscoverAndRegister(_eventStore, EventStoreNamespaceName.Default));
        await _reactors.DiscoverAndRegister(_eventStore, EventStoreNamespaceName.Default);
    }

    [Fact] void should_return_the_failure_to_the_first_caller() => _firstFailure.ShouldEqual(_subscriptionFailure);
    [Fact] async Task should_subscribe_again_on_the_next_registration() => await _observer.Received(2).Subscribe<IReactorObserverSubscriber<TenantReactor>>(
        ObserverType.Reactor, Arg.Any<EventTypeSet>(), _localSilo, null, false);
}
