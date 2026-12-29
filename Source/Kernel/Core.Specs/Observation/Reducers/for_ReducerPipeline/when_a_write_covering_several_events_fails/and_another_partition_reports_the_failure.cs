// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_a_write_covering_several_events_fails;

public class and_another_partition_reports_the_failure : given.a_reducer_with_a_rejected_write
{
    Exception? _error;
    ReducerPageOutcome _page;

    async Task Establish()
    {
        _writes.MaxBatchSize.Returns(2);
        await _sink.BeginBulk();
        _page = await _pipeline.ReducePage([Context(_affected, 10, 3)], FoldPage, createNotification: false);
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => _pipeline.Reduce(Context("other", 13, 1), Fold, createNotification: false));
        if (_error is ReducerSinkWriteFailed failed)
        {
            await Retry(failed.FailedPartitions);
        }
    }

    [Fact] void should_not_report_any_failures_when_the_page_is_queued() => _page.FailedPartitions.ShouldBeEmpty();
    [Fact] void should_report_the_write_failure_on_delivery_to_the_other_partition() => _error.ShouldBeOfExactType<ReducerSinkWriteFailed>();
    [Fact] void should_retry_from_the_first_event() => RetryFrom.ShouldEqual(10UL);
    [Fact] void should_leave_the_watermark_unchanged_when_the_write_fails() => WatermarkAfterFailure.ShouldEqual(9L);
    [Fact] void should_fold_the_retry_from_the_last_stored_state() => CountAfterRetry.ShouldEqual(4);
    [Fact] void should_store_the_last_events_watermark_on_retry() => WatermarkAfterRetry.ShouldEqual(12L);
}
