// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_delivering_events_again_after_a_resume;

public class and_a_batch_in_a_page_holds_an_event_that_was_missed : given.a_counting_reducer
{
    Task Establish() => ReducePage(BatchOf(15));

    Task Because() => ReducePage(BatchOf(12, 15));

    [Fact] void should_count_every_event_once() => Count.ShouldEqual(2L);
}
