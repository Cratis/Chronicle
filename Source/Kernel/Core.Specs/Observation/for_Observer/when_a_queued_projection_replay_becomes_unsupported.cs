// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Projections.for_ProjectionsManager.given;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// A change to the projection's sink can invalidate a replay while it waits behind catch-up.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_queued_projection_replay_becomes_unsupported : given.an_observer_with_its_jobs
{
    /// <summary>
    /// Refuses new requests immediately and lets catch-up deliver the held event after dropping the unsupported request.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_refuse_replay_without_stranding_held_events()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Projection, EventTypes = [EventType.Unknown] };
        var definition = a_projections_manager_grain.CreateDefinition(_observerId.Value, "read-model");
        _eventStoreStorage.Projections.Has(_observerId.Value).Returns(true);
        _eventStoreStorage.Projections.Get(_observerId.Value).Returns(definition with { Scope = ProjectionScope.Namespaced });
        AllowReplay();
        EventSequenceNumber through = 9UL;
        EventSequenceNumber live = 10UL;
        _events.Append(through.Value, partition.Value.ToString()!);
        ObserverHasMovedTo(live.Value);
        _stateStorage.State.CatchingUpPartitions.Add(partition);
        await _observer.ReplayPartitionTo(partition, through);
        await _observer.Handle(partition, [_events.Append(live.Value, partition.Value.ToString()!)]);
        _receivedByHealthyClient.ShouldBeEmpty();

        _eventStoreStorage.Projections.Get(_observerId.Value).Returns(definition with { Scope = ProjectionScope.Global });
        var refusal = await Catch.Exception(() => _observer.ReplayPartitionTo(partition, live));
        refusal.ShouldBeOfExactType<GlobalProjectionReplayNotSupported>();

        await _observer.PartitionCaughtUp(partition, through, through);
        StartedRequests<ReplayObserverPartitionRequest>().ShouldBeEmpty();
        StartedRequests<CatchUpObserverPartitionRequest>().Single().FromSequenceNumber.ShouldEqual(live);
        await RunStartedCatchUps();
        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { live });
    }
}
