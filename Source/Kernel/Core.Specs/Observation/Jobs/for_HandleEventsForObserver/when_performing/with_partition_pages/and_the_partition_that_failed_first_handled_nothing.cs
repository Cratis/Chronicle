// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_the_partition_that_failed_first_handled_nothing : given.a_partition_page_with_failures
{
    void Establish()
    {
        Events((6UL, _first), (8UL, _second), (9UL, _second));
        Answers(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "boom"), ObserverSubscriberResult.Failed(8UL, "boom"));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_the_first_failure_before_storing_progress_past_it() => _storedProgressWhenFailed[_first].ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_record_the_second_failure_too() => _storedProgressWhenFailed.ContainsKey(_second).ShouldBeTrue();
}
