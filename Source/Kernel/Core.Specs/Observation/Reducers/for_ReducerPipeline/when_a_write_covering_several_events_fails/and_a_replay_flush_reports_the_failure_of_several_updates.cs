// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_a_write_covering_several_events_fails;

public class and_a_replay_flush_reports_the_failure_of_several_updates : given.a_reducer_with_a_rejected_write
{
    async Task Establish()
    {
        await _sink.BeginReplay(_replay);
        await _pipeline.Reduce(Context(_affected, 10, 3), Fold, createNotification: false);
        await _pipeline.Reduce(Context(_affected, 13, 3), Fold, createNotification: false);
    }

    async Task Because() => await Retry(await _sink.EndReplay(_replay));

    [Fact] void should_retry_from_the_first_event() => RetryFrom.ShouldEqual(10UL);
    [Fact] void should_leave_the_watermark_unchanged_when_the_write_fails() => WatermarkAfterFailure.ShouldEqual(9L);
    [Fact] void should_fold_the_retry_from_the_last_stored_state() => CountAfterRetry.ShouldEqual(4);
    [Fact] void should_store_the_last_events_watermark_on_retry() => WatermarkAfterRetry.ShouldEqual(12L);
}
