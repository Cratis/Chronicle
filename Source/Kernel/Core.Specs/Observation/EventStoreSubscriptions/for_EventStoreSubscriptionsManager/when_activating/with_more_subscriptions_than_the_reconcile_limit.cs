// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_activating;

public class with_more_subscriptions_than_the_reconcile_limit : given.a_manager_over_several_namespaces
{
    readonly ConcurrentDictionary<string, byte> _started = new();
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _startedBeforeRelease;
    Exception? _error;

    void Establish()
    {
        _history.Commit(DefinitionFor() with { Identifier = "second" });
        _history.Commit(DefinitionFor() with { Identifier = "third" });

        foreach (var subscription in new[] { SubscriptionName, "second", "third" })
        {
            var observer = _silo.GrainFactory.GetGrain<IObserver>(KeyFor(EventStoreNamespaceName.Default, subscription));
            observer.Subscribe<IEventStoreSubscriptionObserverSubscriber>(ObserverType.External, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), "Target", Arg.Any<bool>(), Arg.Any<ObserverFilters?>(), true, automatic: true)
                .Returns(async _ =>
                {
                    _started.TryAdd(subscription, 0);
                    await _release.Task;
                    if (subscription == SubscriptionName)
                    {
                        throw new InvalidOperationException();
                    }
                });
        }
    }

    async Task Because()
    {
        var activation = _manager.OnActivateAsync(CancellationToken.None);
        _startedBeforeRelease = _started.Count;
        _release.SetResult();
        _error = await Catch.Exception(() => activation);
    }

    [Fact] void should_start_only_the_admission_limit() => _startedBeforeRelease.ShouldEqual(2);
    [Fact] void should_attempt_every_subscription_even_after_a_failure() => _started.Count.ShouldEqual(3);
    [Fact] void should_complete_activation_without_failing() => _error.ShouldBeNull();
}
