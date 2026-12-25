// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_the_step_runs_again_after_stopping_before_the_read_model_was_stored : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [1UL, 2UL, 3UL];
        _eventsPerBatch = 1;
        _observerServiceClient.SettleWritesFor(Arg.Any<ObserverDetails>(), Partition).Returns(Task.FromException(new TimeoutException()), Task.CompletedTask);
    }

    long? _countAfterFirstRun;

    async Task Because()
    {
        await Perform();
        _countAfterFirstRun = StoredCount;
        await UseNewActivation();
        await Perform();
    }

    [Fact] void should_keep_the_stored_read_model_until_the_second_run() => _countAfterFirstRun.ShouldEqual(WrongCount);
    [Fact] void should_count_every_event_once() => StoredCount.ShouldEqual(3L);
}
