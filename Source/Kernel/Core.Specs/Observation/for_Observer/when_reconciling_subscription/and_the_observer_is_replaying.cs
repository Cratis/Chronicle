// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_reconciling_subscription;

/// <summary>
/// A replay owns the live subscription it delivers through: reconciling would replace the binding under it.
/// </summary>
public class and_the_observer_is_replaying : given.an_observer
{
    async Task Establish()
    {
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero);
        _stateStorage.State = _stateStorage.State with { IsReplaying = true };
        _storageStats.ResetCounts();
    }

    Task Because() => _observer.ReconcileSubscription<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero, false);

    [Fact] async Task should_stay_replaying() => (await _observer.GetState()).IsReplaying.ShouldBeTrue();
    [Fact] void should_not_write_state() => _storageStats.Writes.ShouldEqual(0);
}
