// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_the_read_model_is_changed;

public class and_a_live_event_follows_at_once : given.a_subscriber_that_has_handled_an_event
{
    ObserverSubscriberResult _result;

    async Task Because()
    {
        Change();
        _result = await Deliver(_nextEvent);
    }

    [Fact] void should_handle_the_event_with_a_pipeline_for_the_changed_read_model() => _ = _changedPipeline.Received(1).Handle(_nextEvent);
    [Fact] void should_not_handle_the_event_with_the_pipeline_it_held() => _ = _cachedPipeline.DidNotReceive().Handle(Arg.Any<AppendedEvent>());
    [Fact] void should_succeed() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
}
