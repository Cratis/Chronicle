// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_looking_for_disconnected_projections;

public class and_an_observer_was_left_disconnected : given.a_projections_manager_grain
{
    ProjectionDefinition _definition;

    async Task Establish()
    {
        await _silo.TimerRegistry.FireAllAsync();
        _definition = CreateDefinition("the-projection", "the-read-model");
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _definitionComparer.Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
        await _grain.Register([_definition]);
        await _silo.TimerRegistry.FireAllAsync();

        // The manager believes it subscribed the observer, and the observer says it is established, but what is stored says it
        // is disconnected: it lost its subscription without telling anyone.
        _observerStates.GetAll().Returns(Task.FromResult<IEnumerable<ObserverState>>(
            [new ObserverState(_definition.Identifier.Value, EventSequenceNumber.First, ObserverRunningState.Disconnected, new HashSet<Concepts.Keys.Key>(), new HashSet<Concepts.Keys.Key>(), [], FailedPartitionCount.Zero, false, false)]));
        _observerGrain.ClearReceivedCalls();
    }

    async Task Because() => await _grain.SubscribeDisconnectedProjections();

    [Fact]
    async Task should_subscribe_the_observer_again() =>
        await _observerGrain.Received().ReconcileSubscription<IProjectionObserverSubscriber>(
            ObserverType.Projection,
            Arg.Any<EventTypeSet>(),
            Arg.Any<SiloAddress>(),
            Arg.Any<bool>(),
            Arg.Any<EventGenerationDelivery>());
}
