// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_the_definition_changes_during_a_replay : given.a_pipeline_manager
{
    static readonly SinkTypeId _sinkType = "df371e5d-b244-48d0-aaad-f298a127dd92";

    IProjectionPipeline _current;

    async Task Establish()
    {
        var original = new ReadModelDefinition(
            "model",
            "models",
            "Model",
            ReadModelOwner.None,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            new SinkDefinition(SinkConfigurationId.None, _sinkType),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
            []);
        var changed = original with { Indexes = [new IndexDefinition("added")] };

        _sink.IsInBulkMode.Returns(true);
        _sink.HasOpenWindow.Returns(true);

        var factory = Substitute.For<ISinkFactory>();
        factory.TypeId.Returns(_sinkType);
        factory.CreateFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), original).Returns(_sink);
        factory.CreateFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), changed).Returns(Substitute.For<ISink>());

        var sinks = new Storage.Sinks.Sinks(_store, _namespace, new KnownInstancesOf<ISinkFactory>([factory]));
        _storage.GetEventStore(_store).GetNamespace(_namespace).Sinks.Returns(sinks);

        _projection.ReadModel.Returns(original);
        await _manager.GetFor(_store, _namespace, _projection);
        _projection.ReadModel.Returns(changed);
        _projection.DefinitionFingerprint.Returns("second");
    }

    async Task Because()
    {
        _current = await _manager.GetFor(_store, _namespace, _projection);
        await _current.FlushBulk();
    }

    [Fact] async Task should_write_to_the_sink_holding_the_replay() => await _sink.Received(1).FlushBulk();
}
