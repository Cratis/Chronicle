// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_every_partition_is_disconnected : given.a_partition_page_with_failures
{
    void Establish()
    {
        Events((6UL, _first), (8UL, _second));
        Answers(ObserverSubscriberResult.Disconnected(), ObserverSubscriberResult.Disconnected());
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_only_the_first_as_failed() => _storedProgressWhenFailed.Keys.ShouldContainOnly(_first);
    [Fact] void should_not_store_progress_past_them() => _performState.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
