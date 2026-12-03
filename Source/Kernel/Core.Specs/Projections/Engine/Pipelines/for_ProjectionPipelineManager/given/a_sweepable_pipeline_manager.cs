// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Graphs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine.Graphs;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager.given;

public class a_sweepable_pipeline_manager : a_materializing_pipeline_manager
{
    protected readonly ManualTimeProvider _time = new();
    protected readonly TimeSpan _deadline = TimeSpan.FromSeconds(10);
    protected IProjection _graphProjection;
    protected ObserverDetails _observer;
    protected ProjectionCatchupHandler _catchup;

    void Establish()
    {
        var mappings = new GraphEventMappings();
        mappings.Nodes.Add(new GraphNodeMapping("Person", "id", e => e.Context.EventSourceId.Value, [], [], false, false));
        _graphProjection = Substitute.For<IProjection>();
        _graphProjection.Identifier.Returns(_projection.Identifier);
        _graphProjection.EventSequenceId.Returns(_projection.EventSequenceId);
        _graphProjection.ReadModel.Returns(_readModel);
        _graphProjection.DefinitionFingerprint.Returns("graph");
        _graphProjection.Graph.Returns(new GraphProjectionPlan(new GraphDefinition("people", [], []), new Dictionary<EventType, GraphEventMappings> { [_first] = mappings }));
        _observer = new(new(_projection.Identifier.Value, _store, _namespace, _projection.EventSequenceId), ObserverType.Projection);
        _manager = CreateManager(Substitute.For<IReadModelSinkProvenance>(), _time);
        _catchup = new(Substitute.For<IProjectionsManager>(), _manager, _grainFactory, NullLogger<ProjectionCatchupHandler>.Instance);
    }

    protected IProjectionPipeline? FindBinding() =>
        _manager.TryGetFor(_store, _namespace, _projection.Identifier, out var binding) ? binding.Pipeline : null;

    protected Task ExpireIdleBindings()
    {
        _manager.SweepIdle();
        for (var elapsed = TimeSpan.Zero; elapsed < ProjectionPipelineManager.IdleTimeout; elapsed += ProjectionPipelineManager.SweepInterval)
        {
            _time.Advance(ProjectionPipelineManager.SweepInterval);
            _manager.SweepIdle();
        }
        return Task.CompletedTask;
    }
}
