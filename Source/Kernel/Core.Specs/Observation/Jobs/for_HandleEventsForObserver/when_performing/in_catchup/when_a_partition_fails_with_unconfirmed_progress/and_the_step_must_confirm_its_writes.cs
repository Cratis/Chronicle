// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.in_catchup.when_a_partition_fails_with_unconfirmed_progress;

public class and_the_step_must_confirm_its_writes : given.a_debouncing_job_step
{
    [Theory]
    [InlineData(ObserverSubscriberState.Failed)]
    [InlineData(ObserverSubscriberState.Disconnected)]
    [InlineData(null)]
    public async Task should_confirm_before_recording_without_saving_progress(ObserverSubscriberState? state)
    {
        ArrangeFailedDelivery(state);
        var confirmations = 0;
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false)
            .Returns(_ =>
            {
                confirmations++;
                return Task.FromResult(Windows(Guid.Empty));
            });
        var confirmationsAtReport = 0;
        var checkpointAtReport = EventSequenceNumber.Max;
        _observer.When(_ => _.PartitionFailed((Key)"module", (EventSequenceNumber)3UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>()))
            .Do(_ =>
            {
                confirmationsAtReport = confirmations;
                checkpointAtReport = _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber;
            });

        await _jobStep.InvokePerformStep(_performState);

        confirmationsAtReport.ShouldEqual(2);
        checkpointAtReport.ShouldEqual(EventSequenceNumber.Unavailable);
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
        await _observer.Received(1).PartitionFailed((Key)"module", (EventSequenceNumber)3UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_leave_the_partition_and_checkpoint_alone_when_the_window_cannot_be_confirmed(bool replaced)
    {
        ArrangeFailedDelivery(ObserverSubscriberState.Failed);
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(
            Task.FromResult(Windows(Guid.Empty)),
            replaced ? Task.FromResult(Windows(Guid.NewGuid())) : Task.FromException<IReadOnlyDictionary<SiloAddress, Guid[]>>(new ObserverFlushFailed()));

        var outcome = await _jobStep.InvokePerformStep(_performState);

        await _observer.DidNotReceive().PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>());
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
        outcome.TryGetResult(out var result).ShouldBeTrue();
        result.TryGetError(out _).ShouldBeTrue();
    }

    [Fact]
    public async Task should_not_record_a_named_failure_when_another_silo_did_not_confirm()
    {
        ArrangeFailedDelivery(ObserverSubscriberState.Failed, namesWrite: true);
        var marked = Substitute.For<IObserverService>();
        var offline = Substitute.For<IObserverService>();
        marked.FlushFor(Arg.Any<ObserverDetails>(), false).Returns(Task.FromException<Guid[]>(new BulkWindowHasFailedWrites()));
        offline.FlushFor(Arg.Any<ObserverDetails>(), false).Returns(Task.FromException<Guid[]>(new ObserverFlushFailed()));
        Dictionary<SiloAddress, IObserverService> silos = new()
        {
            [SiloAddress.FromParsableString("127.0.0.1:11111@1")] = marked,
            [SiloAddress.FromParsableString("127.0.0.1:11112@1")] = offline
        };
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(
            _ => Task.FromResult(Windows(Guid.Empty)),
            call => ObserverServiceClient.FlushSilosFor(silos, call.Arg<ObserverDetails>(), false));

        await _jobStep.InvokePerformStep(_performState);

        await _observer.DidNotReceive().PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>());
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    }

    [Fact]
    public async Task should_redeliver_uncheckpointed_events_when_the_walk_restarts()
    {
        ArrangeFailedDelivery(ObserverSubscriberState.Failed);
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(
            Task.FromResult(Windows(Guid.Empty)),
            Task.FromException<IReadOnlyDictionary<SiloAddress, Guid[]>>(new ObserverFlushFailed()));
        await _jobStep.InvokePerformStep(_performState);

        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(Task.FromResult(Windows(Guid.Empty)));
        _eventCursor.MoveNext().Returns(true, false);
        _observerSubscriber.ClearReceivedCalls();
        await _jobStep.InvokePerformStep(_stateStorage.State);

        _startSequenceNumber.ShouldEqual(EventSequenceNumber.First);
        await _observerSubscriber.Received(1).OnNext((Key)"module", Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == (EventSequenceNumber)1UL), Arg.Any<ObserverSubscriberContext>());
        await _observerSubscriber.Received(1).OnNext((Key)"feature", Arg.Is<IEnumerable<AppendedEvent>>(events => events.Single().Context.SequenceNumber == (EventSequenceNumber)2UL), Arg.Any<ObserverSubscriberContext>());
    }

    void ArrangeFailedDelivery(ObserverSubscriberState? state, bool namesWrite = false)
    {
        _performState.EventObservationState = EventObservationState.Initial;
        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var position = call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber;
                if (position != (EventSequenceNumber)3UL)
                {
                    return Task.FromResult(ObserverSubscriberResult.Ok(position));
                }

                if (state is null)
                {
                    return Task.FromException<ObserverSubscriberResult>(new InvalidOperationException("Subscriber failure"));
                }

                var answer = new ObserverSubscriberResult(state.Value, EventSequenceNumber.Unavailable, ["Subscriber failure"], string.Empty);
                return Task.FromResult(namesWrite ? answer with { FailedPartition = (Key)"module", FailedAt = position } : answer);
            });
    }

    static IReadOnlyDictionary<SiloAddress, Guid[]> Windows(Guid window) => new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [window] };
}
