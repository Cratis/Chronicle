// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_the_events_fit_in_one_batch : given.a_reducer_partition_with_a_wrong_read_model
{
    Task Because() => Perform();

    [Fact] void should_replace_the_wrong_read_model() => StoredCount.ShouldEqual(2L);
    [Fact] void should_report_that_the_read_model_was_replaced() => ReportedReadModelReplaced.ShouldBeTrue();
}
