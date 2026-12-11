// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_reducing_in_a_rehearsal;

public class and_only_main_has_the_instance : given.a_pipeline_over_an_overlay
{
    async Task Because() => await _pipeline.Reduce(Context(3), CountVisit);

    [Fact] void should_fold_the_rehearsal_s_event_onto_main_s_state() => VisitsIn(_rehearsal.Collection[_key.Value.ToString()!]).ShouldEqual(3L);
    [Fact] void should_leave_main_as_it_was() => VisitsIn(_main.Collection[_key.Value.ToString()!]).ShouldEqual(2L);
}
