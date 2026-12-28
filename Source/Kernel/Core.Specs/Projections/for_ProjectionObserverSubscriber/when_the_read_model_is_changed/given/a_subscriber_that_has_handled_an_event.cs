// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;

using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed.given;

/// <summary>
/// A subscriber that holds a pipeline for the read model's first container. The projection's own definition never changes, and the
/// pipeline manager binds no pipeline, as after the eviction that follows a changed read model.
/// </summary>
public class a_subscriber_that_has_handled_an_event : for_ProjectionObserverSubscriber.given.a_subscriber_with_a_cached_pipeline
{
    protected ReadModelDefinition _changed;
    protected EngineProjection _changedProjection;
    protected IProjectionPipeline _changedPipeline;
    protected AppendedEvent _nextEvent;

    protected override IProjectionPipelineManager CreateSubscriberPipelineManager()
    {
        _projection.Identifier.Returns((ProjectionId)_key.ObserverId);
        _projection.DefinitionFingerprint.Returns("the-definition");
        return base.CreateSubscriberPipelineManager();
    }

    async Task Establish()
    {
        _nextEvent = EventAt(43);
        _engineProjections.TryGetDefinitionFingerprint(_key.EventStore, _key.ObserverId, out Arg.Any<string?>())
            .Returns(call =>
            {
                call[2] = "the-definition";
                return true;
            });

        _changed = _readModel with { ContainerName = "another-container" };
        _changedProjection = Substitute.For<EngineProjection>();
        _changedProjection.Identifier.Returns((ProjectionId)_key.ObserverId);
        _changedProjection.DefinitionFingerprint.Returns("the-definition");
        _changedProjection.ReadModel.Returns(_changed);
        _changedProjection.Accepts(Arg.Any<EventType>()).Returns(true);
        _changedPipeline = Substitute.For<IProjectionPipeline>();
        _factory.Create(_key.EventStore, _key.Namespace, Arg.Any<ProjectionDefinition>(), _changed).Returns(_changedProjection);
        var binding = new ProjectionPipelineBinding(_changedProjection, _changedPipeline);
        _pipelines.GetBindingFor(_key.EventStore, _key.Namespace, _changedProjection, Arg.Any<Func<bool>>())
            .Returns(binding);

        foreach (var pipeline in new[] { _cachedPipeline, _changedPipeline })
        {
            pipeline.Handle(Arg.Any<AppendedEvent>())
                .Returns(call => ProjectionEventContext.Empty(Substitute.For<Changes.IObjectComparer>(), call.Arg<AppendedEvent>()));
        }

        await Deliver(EventAt(42));
        _factory.ClearReceivedCalls();
        _cachedPipeline.ClearReceivedCalls();
    }

    protected void Change()
    {
        _readModelGrain.GetDefinition().Returns(_changed);
        Announce(_changed);
    }

    protected void Announce(ReadModelDefinition definition) => _announced.Set(_announced.Begin(), _key.EventStore, [definition]);

    protected Task<ObserverSubscriberResult> Deliver(AppendedEvent @event) => _subscriber.OnNext("the-partition", [@event], new(null));

    static AppendedEvent EventAt(EventSequenceNumber sequenceNumber)
    {
        var @event = AppendedEvent.EmptyWithEventType(new("accepted-event", 1));
        return @event with { Context = @event.Context with { SequenceNumber = sequenceNumber } };
    }
}
