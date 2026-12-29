// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_replaying_a_reducer_partition;

public class and_held_back_writes_can_not_be_settled : given.a_reducer_partition_with_a_wrong_read_model
{
    void Establish()
    {
        _events = [1UL, 2UL, 3UL];
        _eventsPerBatch = 1;
        _observerServiceClient.SettleWritesFor(Arg.Any<ObserverDetails>(), Partition).Returns(Task.FromException(new TimeoutException()));
    }

    Task Because() => Perform();

    [Fact] void should_keep_the_stored_read_model() => StoredCount.ShouldEqual(WrongCount);

    [Fact]
    void should_end_with_a_timeout_at_the_start_of_the_range()
    {
        _result.TryGetResult(out var stepResult);
        TransientTimeouts.TryGetTransientFailure(stepResult, new System.Text.Json.JsonSerializerOptions(), out var failure).ShouldBeTrue();
        failure!.FailedAt.ShouldEqual(EventSequenceNumber.First);
    }
}
