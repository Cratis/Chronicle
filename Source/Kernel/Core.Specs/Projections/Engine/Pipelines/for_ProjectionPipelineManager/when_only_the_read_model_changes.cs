// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_only_the_read_model_changes : given.a_pipeline_manager
{
    IProjectionPipeline _previous;
    IProjectionPipeline _current;
    ReadModelDefinition _changedReadModel;

    async Task Establish()
    {
        var readModel = new ReadModelDefinition(
            "the-model",
            "the-container",
            "The model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new() },
            []);
        _changedReadModel = readModel with { ContainerName = "another-container" };
        var sinks = _storage.GetEventStore(_store).GetNamespace(_namespace).Sinks;
        sinks.GetFor(readModel).Returns(_sink);
        sinks.GetFor(_changedReadModel).Returns(Substitute.For<ISink>());

        _projection.ReadModel.Returns(readModel);
        _previous = await _manager.GetFor(_store, _namespace, _projection);
        _projection.ReadModel.Returns(_changedReadModel);
    }

    async Task Because() => _current = await _manager.GetFor(_store, _namespace, _projection);

    [Fact] void should_replace_the_pipeline() => _current.ShouldNotBeSame(_previous);
    [Fact] void should_use_the_sink_for_the_changed_read_model() => _storage.GetEventStore(_store).GetNamespace(_namespace).Sinks.Received(1).GetFor(_changedReadModel);
}
