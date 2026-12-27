// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ending_bulk;

public class and_a_partition_still_has_an_open_event_at_shutdown : given.a_sink_with_a_rejected_shared_write
{
    FailedPartition[] _reported;

    async Task Because()
    {
        using var next = (await _sink.BeginEvent(Owner, _firstKey, 9UL, sharesDocuments: true))!;
        _reported = (await _sink.EndBulk(Owner, CancellationToken.None)).OrderBy(failure => failure.EventSequenceNumber.Value).ToArray();
    }

    [Fact] void should_report_both_failures_without_waiting_for_the_open_event_to_end() =>
        _reported.Select(failure => (failure.EventSourceId, failure.EventSequenceNumber.Value)).ShouldEqual([(_firstKey, 1UL), (_secondKey, 2UL)]);
}
