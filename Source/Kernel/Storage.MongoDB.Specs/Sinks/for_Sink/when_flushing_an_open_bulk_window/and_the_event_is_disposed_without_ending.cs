// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_flushing_an_open_bulk_window;

public class and_the_event_is_disposed_without_ending : given.a_sink_with_a_rejected_shared_write
{
    FailedPartition[] _reported;

    async Task Because()
    {
        using (var next = (await _sink.BeginEvent(Owner, _firstKey, 9UL, sharesDocuments: true))!)
        {
            await _sink.FlushBulk(Owner);
        }

        _reported = (await _sink.FlushBulk(Owner)).FailedPartitions.ToArray();
    }

    [Fact] void should_leave_the_earlier_failure_for_the_next_drain() =>
        (_reported.Single().EventSourceId, _reported.Single().EventSequenceNumber.Value).ShouldEqual((_firstKey, 1UL));
}
