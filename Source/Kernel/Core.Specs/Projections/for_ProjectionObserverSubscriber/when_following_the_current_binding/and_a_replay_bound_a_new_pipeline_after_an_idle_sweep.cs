// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_following_the_current_binding;

/// <summary>
/// The idle sweep released the held pipeline and a replay then bound a new one: delivery and the decision whether to wait
/// for production use the replay's pipeline.
/// </summary>
public class and_a_replay_bound_a_new_pipeline_after_an_idle_sweep : given.a_subscriber_with_a_cached_pipeline
{
    AppendedEvent _event;
    IProjectionPipeline _replayPipeline;
    ObserverSubscriberResult _result;

    protected override IProjectionPipelineManager CreateSubscriberPipelineManager()
    {
        _projection.Identifier.Returns((ProjectionId)_key.ObserverId);
        _projection.DefinitionFingerprint.Returns("same");
        return _pipelines;
    }

    void Establish()
    {
        _event = AppendedEvent.EmptyWithEventType(new("accepted-event", 1));
        _event = _event with { Context = _event.Context with { SequenceNumber = 42 } };
        _engineProjections.TryGetDefinitionFingerprint(_key.EventStore, _key.ObserverId, out Arg.Any<string?>())
            .Returns(call =>
            {
                call[2] = "same";
                return true;
            });

        _replayPipeline = Substitute.For<IProjectionPipeline>();
        _replayPipeline.IsReplaying().Returns(true);
        _replayPipeline.Handle(_event).Returns(ProjectionEventContext.Empty(Substitute.For<Changes.IObjectComparer>(), _event));
        var binding = new ProjectionPipelineBinding(_projection, _replayPipeline);
        _pipelines.TryGetCurrent(_key.EventStore, _key.Namespace, _projection.Identifier, out Arg.Any<ProjectionPipelineBinding?>())
            .Returns(call =>
            {
                call[3] = binding;
                return true;
            });
    }

    async Task Because() => _result = await _subscriber.OnNext("the-partition", [_event], new(null));

    [Fact] void should_handle_the_event_with_the_replay_pipeline() => _ = _replayPipeline.Received(1).Handle(_event);
    [Fact] void should_not_handle_the_event_with_the_held_pipeline() => _ = _cachedPipeline.DidNotReceive().Handle(Arg.Any<AppendedEvent>());
    [Fact] void should_ask_the_replay_pipeline_whether_it_is_replaying() => _replayPipeline.Received().IsReplaying();
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
