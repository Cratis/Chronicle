// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

public class and_running_again_after_a_partition_was_deferred : given.a_deferred_partition
{
    async Task Establish()
    {
        _eventCursor.MoveNext().Returns(true, false, true, false);
        await _jobStep.InvokePerformStep(_performState);
        _handledBatches.Clear();
    }

    async Task Because() => _result = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_leave_the_deferred_events_to_the_recovery() => DeliveriesAsText().ShouldEqual("feature:2");
}
