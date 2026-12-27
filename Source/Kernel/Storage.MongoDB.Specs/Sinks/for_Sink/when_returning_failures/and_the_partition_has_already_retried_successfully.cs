// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_returning_failures;

public class and_the_partition_has_already_retried_successfully : given.a_sink_with_a_rejected_shared_write
{
    FailedPartition _stale;
    FailedPartition[] _reported;

    async Task Establish()
    {
        _stale = await ReportDependentFailure();
        await _sink.BeginBulk();
        await QueueEvent(Owner, _secondKey, _firstKey, 2UL, 1);
        await _sink.FlushBulk();
    }

    async Task Because()
    {
        _sink.ReturnFailures(Owner, [_stale]);
        _reported = (await _sink.FlushBulk()).FailedPartitions.ToArray();
    }

    [Fact] void should_not_report_a_failure_that_the_retry_has_already_resolved() => _reported.ShouldBeEmpty();
    [Fact] void should_have_written_the_retry() => WrittenValuesFor(_firstKey).ShouldEqual([1]);
}
