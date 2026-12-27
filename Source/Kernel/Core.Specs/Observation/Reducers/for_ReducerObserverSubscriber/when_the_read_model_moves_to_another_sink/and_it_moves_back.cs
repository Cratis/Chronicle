// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_read_model_moves_to_another_sink;

public class and_it_moves_back : given.a_subscriber_that_has_handled_an_event
{
    async Task Because()
    {
        Move();
        await Deliver(ObservationOrigin.Live);
        _hasMoved = false;
        Announce(_former);
        await Deliver(ObservationOrigin.Live);
    }

    [Fact] void should_deliver_only_the_first_event_to_the_sink_it_left() => _ = _secondPipeline.Received(1).Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>());
    [Fact] void should_deliver_the_next_event_to_the_former_sink() => _ = _firstPipeline.Received(1).Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>());
    [Fact] void should_build_a_pipeline_for_each_move() => _ = _pipelineFactory.Received(2).Create(_key.EventStore, _key.Namespace, Arg.Any<ReducerDefinition>());
}
