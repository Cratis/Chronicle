// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_a_partition_handled_more_than_two_that_are_disconnected : given.a_partition_page_with_failures
{
    void Establish()
    {
        Events((6UL, _first), (7UL, _second), (8UL, _third));
        Answers(ObserverSubscriberResult.Disconnected(), ObserverSubscriberResult.Disconnected(), ObserverSubscriberResult.Ok(8UL));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_both_as_failed() => _storedProgressWhenFailed.Keys.ShouldContainOnly(_first, _second);
    [Fact] void should_store_the_progress_of_the_one_that_succeeded() => _performState.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)8UL);
}
