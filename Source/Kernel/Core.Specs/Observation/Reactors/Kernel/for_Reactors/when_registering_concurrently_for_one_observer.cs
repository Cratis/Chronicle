// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Reactors.Kernel.for_Reactors;

public class when_registering_concurrently_for_one_observer : given.registrations
{
    readonly TaskCompletionSource _subscribing = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _complete = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _allWaitedForSubscription;

    void Establish() => _observer.Subscribe<IReactorObserverSubscriber<TenantReactor>>(ObserverType.Reactor, Arg.Any<EventTypeSet>(), _localSilo, null, false)
        .Returns(_ =>
        {
            _subscribing.TrySetResult();
            return _complete.Task;
        });

    async Task Because()
    {
        var first = _reactors.DiscoverAndRegister(_eventStore, EventStoreNamespaceName.Default);
        Task[] followers;
        try
        {
            await _subscribing.Task.WaitAsync(TimeSpan.FromSeconds(5));
            followers = Enumerable.Range(0, 4).Select(_ => _reactors.DiscoverAndRegister(_eventStore, EventStoreNamespaceName.Default)).ToArray();
            _allWaitedForSubscription = followers.All(_ => !_.IsCompleted);
        }
        finally
        {
            _complete.TrySetResult();
        }

        await Task.WhenAll([first, .. followers]).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_make_every_caller_wait_for_the_subscription() => _allWaitedForSubscription.ShouldBeTrue();
    [Fact] async Task should_subscribe_once() => await _observer.Received(1).Subscribe<IReactorObserverSubscriber<TenantReactor>>(
        ObserverType.Reactor, Arg.Any<EventTypeSet>(), _localSilo, null, false);
}
