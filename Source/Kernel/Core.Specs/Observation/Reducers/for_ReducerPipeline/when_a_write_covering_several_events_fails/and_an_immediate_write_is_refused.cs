// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_a_write_covering_several_events_fails;

public class and_an_immediate_write_is_refused : given.a_reducer_with_a_rejected_write
{
    Exception? _error;

    void Establish() => _refuseImmediateWrite = true;

    async Task Because()
    {
        // Open a window after reading the document so the guard has no cached watermark and writes immediately.
        _error = await Catch.Exception(() => _pipeline.Reduce(
            Context(_affected, 10, 3),
            async (events, previous) =>
            {
                await _sink.BeginBulk();
                return await Fold(events, previous);
            },
            createNotification: false));

        _refuseImmediateWrite = false;
        if (_error is ReducerSinkWriteFailed failed)
        {
            await Retry(failed.FailedPartitions);
        }
    }

    [Fact] void should_report_the_refusal_as_a_write_failure() => _error.ShouldBeOfExactType<ReducerSinkWriteFailed>();
    [Fact] void should_retry_from_the_first_event() => RetryFrom.ShouldEqual(10UL);
    [Fact] void should_leave_the_watermark_unchanged_when_the_write_fails() => WatermarkAfterFailure.ShouldEqual(9L);
    [Fact] void should_fold_the_retry_from_the_last_stored_state() => CountAfterRetry.ShouldEqual(4);
    [Fact] void should_store_the_last_events_watermark_on_retry() => WatermarkAfterRetry.ShouldEqual(12L);
}
