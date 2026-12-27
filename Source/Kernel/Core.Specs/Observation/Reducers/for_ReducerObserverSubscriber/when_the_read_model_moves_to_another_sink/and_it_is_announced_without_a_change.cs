// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_read_model_moves_to_another_sink;

public class and_it_is_announced_without_a_change : given.a_subscriber_that_has_handled_an_event
{
    async Task Because()
    {
        Announce(_former with { });
        await Deliver(ObservationOrigin.Live);
        Announce(_former with { });
        await Deliver(ObservationOrigin.Live);
    }

    [Fact] void should_not_build_another_pipeline() => _ = _pipelineFactory.DidNotReceive().Create(_key.EventStore, _key.Namespace, Arg.Any<ReducerDefinition>());
    [Fact] void should_keep_delivering_through_its_pipeline() => _ = _firstPipeline.Received(2).Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>());
}
