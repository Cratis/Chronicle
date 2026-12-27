// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

public class and_running_again_after_the_recovery_of_a_deferred_partition_ended : given.a_deferred_partition
{
    async Task Establish()
    {
        _eventCursor.MoveNext().Returns(true, false, true, false);
        await _jobStep.InvokePerformStep(_performState);
        _handledBatches.Clear();
        _storedFailedPartitions.Remove("module");
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_deliver_the_events_nobody_recovers_any_more() => DeliveriesAsText().ShouldEqual("module:1|feature:2");
}
