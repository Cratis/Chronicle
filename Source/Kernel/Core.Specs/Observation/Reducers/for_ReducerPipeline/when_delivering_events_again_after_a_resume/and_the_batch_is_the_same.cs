// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_delivering_events_again_after_a_resume;

public class and_the_batch_is_the_same : given.a_counting_reducer
{
    Task Establish() => Reduce(BatchOf(1, 2, 3));

    Task Because() => Reduce(BatchOf(1, 2, 3));

    [Fact] void should_count_every_event_once() => Count.ShouldEqual(3L);
}
