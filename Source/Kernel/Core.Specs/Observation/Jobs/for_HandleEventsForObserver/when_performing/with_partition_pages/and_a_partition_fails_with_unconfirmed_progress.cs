// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_a_partition_fails_with_unconfirmed_progress : given.a_partition_page_job_step
{
    int _confirmations;
    int _confirmationsAtReport;

    protected override Configuration.Jobs CreateJobsConfig() => new() { StepCheckpointBatchInterval = 3 };

    void Establish()
    {
        _performState.EventObservationState = EventObservationState.Initial;
        _eventCursor.MoveNext().Returns(true, true, false);
        _eventCursor.Current.Returns([CreateEvent(1UL, "module")], [CreateEvent(2UL, "feature")]);
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult> { [(Key)"module"] = ObserverSubscriberResult.Ok(1UL) }),
                new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult> { [(Key)"feature"] = ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Subscriber failure") }));
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(_ =>
        {
            _confirmations++;
            return Task.FromResult<IReadOnlyDictionary<SiloAddress, Guid[]>>(new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [] });
        });
        _observer.When(_ => _.PartitionFailed((Key)"feature", (EventSequenceNumber)2UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling))
            .Do(_ => _confirmationsAtReport = _confirmations);
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_confirm_before_recording_the_partition_failure() => _confirmationsAtReport.ShouldEqual(2);
}
