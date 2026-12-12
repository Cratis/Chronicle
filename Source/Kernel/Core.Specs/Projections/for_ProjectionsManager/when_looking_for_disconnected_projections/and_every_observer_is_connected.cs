// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_looking_for_disconnected_projections;

public class and_every_observer_is_connected : given.a_projections_manager_grain
{
    async Task Establish()
    {
        await _silo.TimerRegistry.FireAllAsync();
        var definition = CreateDefinition("the-projection", "the-read-model");
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _definitionComparer.Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
        await _grain.Register([definition]);
        await _silo.TimerRegistry.FireAllAsync();
        _observerStates.GetAll().Returns(Task.FromResult<IEnumerable<ObserverState>>(
            [new ObserverState(definition.Identifier.Value, EventSequenceNumber.First, ObserverRunningState.Active, new HashSet<Concepts.Keys.Key>(), new HashSet<Concepts.Keys.Key>(), [], FailedPartitionCount.Zero, false, false)]));
        _observerGrain.ClearReceivedCalls();
    }

    async Task Because() => await _grain.SubscribeDisconnectedProjections();

    [Fact]
    async Task should_not_touch_the_observer() =>
        await _observerGrain.DidNotReceive().ReconcileSubscription<IProjectionObserverSubscriber>(
            Arg.Any<ObserverType>(),
            Arg.Any<EventTypeSet>(),
            Arg.Any<SiloAddress>(),
            Arg.Any<bool>(),
            Arg.Any<EventGenerationDelivery>());
}
