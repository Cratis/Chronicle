// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.when_registering_with_version;

public class and_the_version_changes_for_every_projection_in_many_namespaces : given.a_projections_manager_grain
{
    const int ProjectionCount = 40;
    const int NamespaceCount = 10;

    ProjectionDefinition[] _incoming;

    void Establish()
    {
        _incoming = [.. Enumerable.Range(0, ProjectionCount).Select(index => CreateDefinition($"projection-{index}", "the-read-model"))];
        _state.Projections = [.. _incoming.Select(definition => definition with { Version = "1.0.0" })];
        _readModelDefinitions = [CreateReadModelDefinition("the-read-model")];
        _namespaces.GetAll().Returns(Enumerable.Range(0, NamespaceCount).Select(index => new EventStoreNamespaceName($"namespace-{index}")).ToArray());
        _definitionComparer
            .Compare(Arg.Any<ProjectionKey>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ProjectionDefinition>())
            .Returns(ProjectionDefinitionCompareResult.Same);
    }

    async Task Because() => await _grain.Register(_incoming, version: "1.1.0");

    [Fact] void should_record_the_new_version_on_every_projection() => _state.Projections.ShouldEachConformTo(definition => definition.Version == "1.1.0");
    [Fact] async Task should_write_the_manager_state_once() => await _stateStorage.Received(1).WriteStateAsync();
    [Fact] async Task should_not_register_anything_with_the_engine() => await _projectionsServiceClient.DidNotReceive().Register(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ProjectionDefinition>>());
    [Fact] async Task should_not_build_a_projection_for_any_namespace() => await _projectionFactory.DidNotReceive().Create(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ProjectionDefinition>(), Arg.Any<ReadModelDefinition>());
    [Fact] async Task should_set_each_definition_on_its_projection_grain_once() => await _projectionGrain.Received(ProjectionCount).SetDefinition(Arg.Any<ProjectionDefinition>());

    [Fact]
    void should_not_subscribe_any_observer() => _observerGrain.ReceivedCalls()
        .Where(call => string.Equals(call.GetMethodInfo().Name, nameof(Observation.IObserver.Subscribe), StringComparison.Ordinal) ||
            string.Equals(call.GetMethodInfo().Name, nameof(Observation.IObserver.ReconcileSubscription), StringComparison.Ordinal))
        .ShouldBeEmpty();
}
