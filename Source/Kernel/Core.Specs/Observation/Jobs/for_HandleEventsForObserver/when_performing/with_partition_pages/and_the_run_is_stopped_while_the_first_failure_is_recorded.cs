// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_the_run_is_stopped_while_the_first_failure_is_recorded : given.a_partition_page_with_failures
{
    void Establish()
    {
        Events((6UL, _first), (8UL, _second), (9UL, _second));
        Answers(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "boom"), ObserverSubscriberResult.Failed(8UL, "boom"));
        WhenRecordedAsFailed(_first, () => _jobStep.Run!.Close());
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_have_recorded_it() => _storedProgressWhenFailed.ContainsKey(_first).ShouldBeTrue();
    [Fact] void should_not_store_progress_past_it() => _performState.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
