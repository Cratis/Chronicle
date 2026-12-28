// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine.Pipelines;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

/// <summary>
/// The replay's pipeline was built from the changed read model. The subscriber takes that pipeline, and must also take the
/// projection it belongs to, because the event types and the schema come from there.
/// </summary>
public class and_a_replay_has_already_bound_its_pipeline : given.a_subscriber_that_has_handled_an_event
{
    ObserverSubscriberResult _result;

    void Establish()
    {
        Change();
        _projection.Accepts(Arg.Any<EventType>()).Returns(false);
        _changedPipeline.IsReplaying().Returns(true);
        var binding = new ProjectionPipelineBinding(_changedProjection, _changedPipeline);
        _pipelines.TryGetCurrent(_key.EventStore, _key.Namespace, _projection.Identifier, out Arg.Any<ProjectionPipelineBinding?>())
            .Returns(call =>
            {
                call[3] = binding;
                return true;
            });
    }

    async Task Because() => _result = await _subscriber.OnNext("the-partition", [_nextEvent], new(null) { Origin = ObservationOrigin.Replay });

    [Fact] void should_handle_the_event_with_a_pipeline_for_the_changed_read_model() => _ = _changedPipeline.Received(1).Handle(_nextEvent);
    [Fact] void should_not_handle_the_event_with_the_pipeline_it_held() => _ = _cachedPipeline.DidNotReceive().Handle(Arg.Any<AppendedEvent>());
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
