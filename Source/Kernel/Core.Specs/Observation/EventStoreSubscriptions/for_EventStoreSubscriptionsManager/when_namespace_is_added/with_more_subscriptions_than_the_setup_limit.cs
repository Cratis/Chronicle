// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_namespace_is_added;

public class with_more_subscriptions_than_the_setup_limit : given.a_manager_over_several_namespaces
{
    readonly string[] _subscriptions = ["first", "second", "third"];
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly InvalidOperationException _failure = new();
    int _started;
    int _startedBeforeRelease;
    Exception? _error;

    async Task Establish()
    {
        _sourceHas.Add("Tenant9");
        foreach (var subscription in _subscriptions)
        {
            var definition = DefinitionFor() with { Identifier = subscription };
            _history.Commit(definition);
            await _manager.Add(definition);
            var observer = _silo.GrainFactory.GetGrain<IObserver>(KeyFor("Tenant9", subscription));
            observer.Subscribe<IEventStoreSubscriptionObserverSubscriber>(ObserverType.External, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), "Target", Arg.Any<bool>(), Arg.Any<ObserverFilters?>(), true, automatic: true)
                .Returns(async _ =>
                {
                    Interlocked.Increment(ref _started);
                    await _release.Task;
                    if (subscription == _subscriptions[0]) throw _failure;
                });
        }

        await AttachNamespaceAdded();
    }

    async Task Because()
    {
        var pending = _onNamespaceAdded(new("Target", "Tenant9"));
        _startedBeforeRelease = _started;
        _release.SetResult();
        try
        {
            await pending;
        }
        catch (InvalidOperationException exception)
        {
            _error = exception;
        }
    }

    [Fact] void should_start_only_the_configured_number_of_subscriptions() => _startedBeforeRelease.ShouldEqual(2);
    [Fact] void should_attempt_all_subscriptions_even_after_failure() => _started.ShouldEqual(_subscriptions.Length);
    [Fact] void should_preserve_the_subscription_failure() => _error.ShouldEqual(_failure);
}
