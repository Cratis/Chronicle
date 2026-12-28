// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_an_unsliced_batch_in_the_middle_is_not_acknowledged : given.a_client_without_page_delivery
{
    HandleEventsForPartitionResult _progress;
    bool _failed;

    void Establish()
    {
        _answer = (events, call) => Task.FromResult(call == 2
            ? new ObserverSubscriberResult(ObserverSubscriberState.None, EventSequenceNumber.Unavailable, [], string.Empty)
            : ObserverSubscriberResult.Ok(events[^1]));
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(10));
        var batch = 0;
        _eventCursor.MoveNext().Returns(_ => Task.FromResult(++batch <= 3));
        _eventCursor.Current.Returns(_ => new[] { EventOfSize((ulong)(batch * 10)) });
    }

    async Task Because()
    {
        var result = await _jobStep.InvokePerformStep(_performState);
        result.TryGetResult(out var stepResult).ShouldBeTrue();
        _failed = stepResult.TryGetError(out var error) && !error.Cancelled;
        _progress = HandleEventsStepResults.ReadProgress(stepResult, new())!;
    }

    [Fact] void should_not_deliver_the_next_batch() => CallsAsText().ShouldEqual("10|20");
    [Fact] void should_fail_without_cancelling() => _failed.ShouldBeTrue();
    [Fact] void should_keep_the_last_handled_position() => _progress.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_not_advance_the_scan_watermark() => _progress.LastScannedEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] Task should_record_one_failure_at_the_unacknowledged_event() => _observer.Received(1).PartitionFailed(
        _performState.Partition, new(20), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
    [Fact] void should_not_prove_coverage() => _progress.AllReadEventsAcknowledged.ShouldBeFalse();
}
