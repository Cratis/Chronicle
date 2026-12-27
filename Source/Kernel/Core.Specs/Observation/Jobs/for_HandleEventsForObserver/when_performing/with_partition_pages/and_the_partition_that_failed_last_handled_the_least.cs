// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

/// <summary>
/// The failures are recorded in the order of the events that failed, which is not the order of the events that were handled.
/// </summary>
public class and_the_partition_that_failed_last_handled_the_least : given.a_partition_page_with_failures
{
    void Establish()
    {
        Events((5UL, _first), (8UL, _second), (9UL, _second), (10UL, _first));
        Answers(ObserverSubscriberResult.Failed(5UL, "boom"), ObserverSubscriberResult.Failed(8UL, "boom"));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_store_the_progress_of_the_partition_that_handled_the_most() => _performState.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)8UL);
    [Fact] void should_never_move_the_stored_progress_back()
    {
        var positions = _storedProgress.Append(_performState.LastSuccessfullyHandledEventSequenceNumber).Where(_ => _.IsActualValue).Select(_ => _.Value).ToArray();
        positions.ShouldEqual(positions.Order().ToArray());
    }
}
