// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_an_older_silo_handles_the_events : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [1UL, 2UL, 3UL];
        _eventsPerBatch = 1;
        _reachesOlderSilo = _ => true;
    }

    Task Because() => Perform();

    [Fact] void should_fold_onto_the_stored_read_model() => StoredCount.ShouldBeGreaterThan(WrongCount);
    [Fact] Task should_not_fail() => ReportedNoFailure();
    [Fact] void should_not_report_that_the_read_model_was_replaced() => ReportedReadModelReplaced.ShouldBeFalse();
    [Fact] void should_warn_once() => CountWarningsThatTheReadModelWasNotCorrected().ShouldEqual(1);
}
