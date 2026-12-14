// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_a_silo_leaves_the_cluster;

public class and_several_namespaces_need_repair : given.a_projections_manager_grain
{
    readonly EventStoreNamespaceName[] _namespaceNames = ["first", "second", "third"];
    readonly TaskCompletionSource<bool> _releaseProbes = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ConcurrentQueue<EventStoreNamespaceName> _checkedNamespaces = [];
    int _namespacesBeforeRelease;

    async Task Establish()
    {
        await _silo.TimerRegistry.FireAllAsync();
        var definition = CreateDefinition("the-projection", "the-read-model");
        _state.Projections = [definition];
        _namespaces.GetAll().Returns(_namespaceNames);
        foreach (var namespaceName in _namespaceNames)
        {
            var observer = Substitute.For<Observation.IObserver>();
            observer.IsSubscriptionEstablished().Returns(_ =>
            {
                _checkedNamespaces.Enqueue(namespaceName);
                return _releaseProbes.Task;
            });
            _observersByKey[new ObserverKey(definition.Identifier, EventStore, namespaceName, definition.EventSequenceId).ToString()] = observer;
        }

        SiloChanged(_otherSilo, SiloStatus.Dead);
        await _silo.TimerRegistry.FireAllAsync();
    }

    async Task Because()
    {
        var repair = _silo.TimerRegistry.FireAllAsync();
        _namespacesBeforeRelease = _checkedNamespaces.Count;
        _releaseProbes.SetResult(true);
        await repair.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact]
    void should_check_every_namespace_two_at_a_time()
    {
        _namespacesBeforeRelease.ShouldEqual(2);
        _checkedNamespaces.ShouldContainOnly(_namespaceNames);
    }
}
