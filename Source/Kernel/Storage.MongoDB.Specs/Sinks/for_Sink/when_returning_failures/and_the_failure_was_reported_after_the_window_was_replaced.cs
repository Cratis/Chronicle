// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_returning_failures;

public class and_the_failure_was_reported_after_the_window_was_replaced : given.a_sink_with_a_rejected_shared_write
{
    FailedPartition _failure;
    FailedPartition[] _reportedAgain;

    async Task Establish()
    {
        await _sink.FlushBulk("another-owner");
        await _sink.BeginBulk();
        await _sink.BeginBulk();
        _failure = await ReportDependentFailure();
    }

    async Task Because()
    {
        _sink.ReturnFailures(Owner, [_failure]);
        _reportedAgain = (await _sink.FlushBulk()).FailedPartitions.ToArray();
    }

    [Fact] void should_hand_out_the_failure_on_the_next_drain() => _reportedAgain.ShouldEqual([_failure]);
}
