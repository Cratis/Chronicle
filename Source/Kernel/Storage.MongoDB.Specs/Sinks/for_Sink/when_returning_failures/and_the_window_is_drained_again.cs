// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_returning_failures;

public class and_the_window_is_drained_again : given.a_sink_with_a_rejected_shared_write
{
    FailedPartition _failure;
    FailedPartition[] _reportedAgain;
    FailedPartition[] _reportedAfterSecondReturn;
    Exception _withoutAnotherReturn;

    async Task Establish() => _failure = await ReportDependentFailure();

    async Task Because()
    {
        _sink.ReturnFailures(Owner, [_failure]);
        _reportedAgain = (await _sink.FlushBulk()).FailedPartitions.ToArray();
        _sink.ReturnFailures(Owner, _reportedAgain);
        _reportedAfterSecondReturn = (await _sink.FlushBulk()).FailedPartitions.ToArray();
        _withoutAnotherReturn = await Catch.Exception(() => _sink.FlushBulk());
    }

    [Fact] void should_hand_out_the_returned_failure_on_the_next_drain() => _reportedAgain.ShouldEqual([_failure]);
    [Fact] void should_hand_out_the_same_failure_after_a_second_return() => _reportedAfterSecondReturn.ShouldEqual([_failure]);
    [Fact] void should_not_hand_it_out_again_without_another_return() => _withoutAnotherReturn.ShouldBeOfExactType<BulkWindowHasFailedWrites>();
}
