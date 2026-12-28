// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed.given;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_following_the_current_binding;

public class and_the_bound_pipeline_has_an_unannounced_read_model : a_subscriber_that_has_handled_an_event
{
    ObserverSubscriberResult _result;

    void Establish()
    {
        // Give the registry a pipeline for a different read model without changing the authoritative definition.
        var binding = new ProjectionPipelineBinding(_changedProjection, _changedPipeline);
        _pipelines.TryGetCurrent(_key.EventStore, _key.Namespace, _projection.Identifier, out Arg.Any<ProjectionPipelineBinding?>())
            .Returns(call =>
            {
                call[3] = binding;
                return true;
            });
    }

    async Task Because() => _result = await Deliver(_nextEvent);

    [Fact] void should_not_route_the_event_to_the_incompatible_pipeline() => _ = _changedPipeline.DidNotReceive().Handle(Arg.Any<AppendedEvent>());
    [Fact] void should_route_the_event_to_the_pipeline_matching_its_definition() => _ = _cachedPipeline.Received(1).Handle(_nextEvent);
    [Fact] void should_acknowledge_the_event() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
