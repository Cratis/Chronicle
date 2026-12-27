// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_delivering_events_again_after_a_resume;

public class and_a_batch_in_a_page_holds_both_counted_and_new_events : given.a_counting_reducer
{
    Task Establish() => ReducePage(BatchOf(1, 2, 3));

    Task Because() => ReducePage(BatchOf(2, 3, 4));

    [Fact] void should_count_every_event_once() => Count.ShouldEqual(4L);
}
