// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_following_the_current_binding;

/// <summary>
/// The idle sweep released the held pipeline and nothing bound a new one: delivery stays on the held pipeline.
/// </summary>
public class and_the_idle_sweep_released_the_held_pipeline : given.a_subscriber_with_a_cached_pipeline
{
    AppendedEvent _event;
    ObserverSubscriberResult _result;

    void Establish()
    {
        _event = AppendedEvent.EmptyWithEventType(new("accepted-event", 1));
        _event = _event with { Context = _event.Context with { SequenceNumber = 42 } };
        _projection.Identifier.Returns((ProjectionId)_key.ObserverId);
        _projection.DefinitionFingerprint.Returns("same");
        _engineProjections.TryGetDefinitionFingerprint(_key.EventStore, _key.ObserverId, out Arg.Any<string?>())
            .Returns(call =>
            {
                call[2] = "same";
                return true;
            });
        _pipelines.TryGetCurrent(_key.EventStore, _key.Namespace, _projection.Identifier, out Arg.Any<ProjectionPipelineBinding?>()).Returns(false);
        _cachedPipeline.Handle(_event).Returns(ProjectionEventContext.Empty(Substitute.For<Changes.IObjectComparer>(), _event));
    }

    async Task Because() => _result = await _subscriber.OnNext("the-partition", [_event], new(null));

    [Fact] void should_handle_the_event_with_the_held_pipeline() => _ = _cachedPipeline.Received(1).Handle(_event);
    [Fact] void should_not_build_another_pipeline() => _ = _pipelines.DidNotReceive().GetBindingFor(_key.EventStore, _key.Namespace, _projection, Arg.Any<Func<bool>>());
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
