// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_no_events_are_left : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish() => _events = [];

    Task Because() => Perform();

    [Fact] void should_remove_the_read_model() => StoredCount.ShouldBeNull();
    [Fact] Task should_not_report_a_failure() => ReportedNoFailure();
    [Fact] void should_report_that_the_read_model_was_replaced() => ReportedReadModelReplaced.ShouldBeTrue();
}
