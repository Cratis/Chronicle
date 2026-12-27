// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_returning_failures;

public class and_the_next_drain_has_a_new_failure : given.a_sink_with_a_rejected_shared_write
{
    static readonly Key _thirdKey = new("third", ArrayIndexers.NoIndexers);

    FailedPartition _returned;
    FailedPartition[] _reported;

    async Task Establish()
    {
        _returned = await ReportDependentFailure();
        await QueueEvent(Owner, _thirdKey, _thirdKey, 3UL, 1);
        _rejectNextBatch = true;
    }

    async Task Because()
    {
        _sink.ReturnFailures(Owner, [_returned]);
        _reported = (await _sink.FlushBulk()).FailedPartitions.ToArray();
    }

    [Fact] void should_report_the_returned_and_new_failures_together() =>
        _reported.OrderBy(failure => failure.EventSequenceNumber.Value).Select(failure => (failure.EventSourceId, failure.EventSequenceNumber.Value))
            .ShouldEqual([(_secondKey, 2UL), (_thirdKey, 3UL)]);
}
