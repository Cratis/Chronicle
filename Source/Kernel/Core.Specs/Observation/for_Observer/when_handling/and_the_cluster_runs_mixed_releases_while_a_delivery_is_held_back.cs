// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// Chronicle #4583: while a silo of an earlier release shares the cluster, the held-back ledger stays in memory only,
/// as it was before it was persisted. An older silo does not know the field and could leave it stale.
/// </summary>
public class and_the_cluster_runs_mixed_releases_while_a_delivery_is_held_back : given.an_observer_with_skip_detection
{
    protected override bool HeldBackFloorIsReached => false;

    int _persisted;

    void Establish()
    {
        PersistStartedPartitionCatchUps();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL };
    }

    async Task Because()
    {
        await _observer.RegisterCatchingUpPartitions(["B"]);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        _persisted = _stateStorage.State.HeldBackDeliveries?.Count() ?? 0;
    }

    [Fact] void should_not_persist_the_held_back_range() => _persisted.ShouldEqual(0);
}
