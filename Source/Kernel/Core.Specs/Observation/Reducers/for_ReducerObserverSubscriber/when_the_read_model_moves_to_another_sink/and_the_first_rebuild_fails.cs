// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_read_model_moves_to_another_sink;

public class and_the_first_rebuild_fails : given.a_subscriber_that_has_handled_an_event
{
    async Task Establish()
    {
        Move();
        _pipelineFactory.Create(_key.EventStore, _key.Namespace, Arg.Any<ReducerDefinition>()).Returns(Task.FromException<IReducerPipeline>(new TimeoutException("Storage unavailable")));
        await Catch.Exception(() => Deliver(ObservationOrigin.Live));
        _pipelineFactory.Create(_key.EventStore, _key.Namespace, Arg.Any<ReducerDefinition>()).Returns(_secondPipeline);
    }

    Task Because() => Deliver(ObservationOrigin.Live);

    [Fact] void should_deliver_through_a_pipeline_for_the_new_sink() => _ = _secondPipeline.Received(1).Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>());
    [Fact] void should_not_deliver_through_the_pipeline_for_the_old_sink() => _ = _firstPipeline.DidNotReceive().Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>());
}
