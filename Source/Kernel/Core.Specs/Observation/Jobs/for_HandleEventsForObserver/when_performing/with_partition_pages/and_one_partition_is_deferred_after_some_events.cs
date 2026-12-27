// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_one_partition_is_deferred_after_some_events : given.a_partition_page_job_step
{
    PartitionDeferral _deferral;
    EventSequenceNumber _checkpointWhenDeferred;

    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), 3UL);
        _eventCursor.Current.Returns([CreateEvent(1UL, "module"), CreateEvent(2UL, "feature"), CreateEvent(3UL, "module"), CreateEvent(4UL, "feature")]);
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [(Key)"module"] = new(ObserverSubscriberState.Deferred, 1UL, [], string.Empty) { Deferral = _deferral },
                [(Key)"feature"] = ObserverSubscriberResult.Ok(4UL)
            }));
        _observer.When(_ => _.PartitionDeferred((Key)"module", _deferral))
            .Do(_ => _checkpointWhenDeferred = _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber);
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_the_deferral() => _observer.Received(1).PartitionDeferred((Key)"module", _deferral);
    [Fact] void should_not_pass_the_deferred_event_before_the_deferral_is_recorded() => (!_checkpointWhenDeferred.IsActualValue || _checkpointWhenDeferred <= (EventSequenceNumber)1UL).ShouldBeTrue();
    [Fact] void should_checkpoint_the_other_partition_afterwards() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)4UL);
}
