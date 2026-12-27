// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_a_queued_write_has_failed;

public class and_only_one_later_event_depends_on_the_rejected_document : for_Sink.given.a_sink_with_a_rejected_shared_write
{
    static readonly Key _independentPartition = new("independent", ArrayIndexers.NoIndexers);

    FailedPartition[] _reported;

    Task Establish() => QueueEvent(Owner, _independentPartition, _secondKey, 3UL, 3);

    async Task Because() => _reported = (await _sink.FlushBulk()).FailedPartitions.ToArray();

    [Fact] void should_not_resend_the_dependent_write() => WrittenValuesFor(_firstKey).ShouldBeEmpty();
    [Fact] void should_still_send_the_independent_write() => WrittenValuesFor(_secondKey).ShouldEqual([3]);
    [Fact] void should_report_only_the_rejected_and_dependent_events_once_each() =>
        _reported.OrderBy(failure => failure.EventSequenceNumber.Value).Select(failure => (failure.EventSourceId, failure.EventSequenceNumber.Value))
            .ShouldEqual([(_firstKey, 1UL), (_secondKey, 2UL)]);
}
