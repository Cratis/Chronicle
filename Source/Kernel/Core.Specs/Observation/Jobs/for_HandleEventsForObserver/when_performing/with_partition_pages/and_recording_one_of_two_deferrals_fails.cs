// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_recording_one_of_two_deferrals_fails : given.a_partition_page_job_step
{
    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        var notRecorded = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), 1UL);
        var recorded = notRecorded with { Id = Guid.NewGuid(), ResumeFrom = 4UL };
        _eventCursor.Current.Returns([CreateEvent(1UL, "module"), CreateEvent(2UL, "feature"), CreateEvent(3UL, "feature"), CreateEvent(4UL, "feature")]);
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [(Key)"feature"] = new(ObserverSubscriberState.Deferred, 3UL, [], string.Empty) { Deferral = recorded },
                [(Key)"module"] = new(ObserverSubscriberState.Deferred, EventSequenceNumber.Unavailable, [], string.Empty) { Deferral = notRecorded }
            }));
        _observer.PartitionDeferred((Key)"module", notRecorded).Returns(Task.FromException(new InvalidOperationException("The store is unavailable")));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_not_checkpoint_past_the_event_that_was_not_recorded() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
