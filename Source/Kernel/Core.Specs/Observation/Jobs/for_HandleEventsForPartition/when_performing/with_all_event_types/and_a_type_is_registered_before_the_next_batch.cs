// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.with_all_event_types;

public class and_a_type_is_registered_before_the_next_batch : given.a_wildcard_replay
{
    void Establish() => _registerOnBatch = 2;

    Task Because() => PerformStep();

    [Fact] void should_deliver_the_new_event_in_sequence_order() => _delivered.ToArray().ShouldEqual([10UL, 20UL, 30UL]);
    [Fact] void should_reopen_after_the_last_scanned_event() => _ranges[1].Start.ShouldEqual((EventSequenceNumber)11UL);
    [Fact] void should_include_the_new_type_in_the_reopened_range() => _ranges[1].Types.ShouldContain(_newType);
    [Fact] void should_report_scanning_through_the_last_event() => _result.LastScannedEventSequenceNumber.ShouldEqual((EventSequenceNumber)30UL);
    [Fact] void should_report_reading_the_new_type() => _result.EventTypesRead.ShouldContain(_newType);
}
