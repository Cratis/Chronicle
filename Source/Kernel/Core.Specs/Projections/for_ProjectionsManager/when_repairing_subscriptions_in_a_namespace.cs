// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager;

[PerFactSpecificationLifecycle] // Each case exercises a different sequence of manager requests.
public class when_repairing_subscriptions_in_a_namespace : given.a_projections_manager_grain
{
    static readonly TimeSpan _cooldown = TimeSpan.FromMinutes(30);
    static readonly EventStoreNamespaceName _namespace = EventStoreNamespaceName.Default;

    async Task Establish()
    {
        await _silo.TimerRegistry.FireAllAsync();
        _state.Projections = [CreateDefinition("the-projection", "the-read-model") with { SubscribesToAllEvents = true }];
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
    }

    [Fact]
    async Task should_share_a_cooldown_across_staggered_queue_requests_for_the_same_namespace()
    {
        _observerGrain.IsSubscriptionEstablished().Returns(false);

        // Both queue shards address the same event-store manager. The first pass has finished before the second shard calls.
        await _grain.RepairSubscribedIn(_namespace, _cooldown);
        _clock.Advance(_cooldown - TimeSpan.FromSeconds(1));
        await _grain.RepairSubscribedIn(_namespace, _cooldown);

        await _observerGrain.Received(1).ReconcileSubscription<IProjectionObserverSubscriber>(
            ObserverType.Projection, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), true);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await _grain.RepairSubscribedIn(_namespace, _cooldown);

        await _observerGrain.Received(2).ReconcileSubscription<IProjectionObserverSubscriber>(
            ObserverType.Projection, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), true);
    }

    [Fact]
    async Task should_not_throttle_another_namespace()
    {
        await _grain.RepairSubscribedIn(_namespace, _cooldown);
        await _grain.RepairSubscribedIn("another-namespace", _cooldown);

        await _observerGrain.Received(2).IsSubscriptionEstablished();
    }

    [Fact]
    async Task should_not_throttle_ordinary_reconciliation()
    {
        await _grain.RepairSubscribedIn(_namespace, _cooldown);
        await _grain.EnsureSubscribedIn(_namespace);

        await _observerGrain.Received(2).IsSubscriptionEstablished();
    }

    [Fact]
    async Task should_leave_an_established_observer_alone_even_when_the_queue_requested_repair()
    {
        _observerGrain.IsSubscriptionEstablished().Returns(true);

        await _grain.RepairSubscribedIn(_namespace, _cooldown);

        await _observerGrain.Received(1).IsSubscriptionEstablished();
        await _observerGrain.DidNotReceive().ReconcileSubscription<IProjectionObserverSubscriber>(
            ObserverType.Projection, Arg.Any<EventTypeSet>(), Arg.Any<SiloAddress>(), Arg.Any<bool>());
        await _observerGrain.DidNotReceive().GetState();
    }
}
