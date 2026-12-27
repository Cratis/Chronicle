// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Storage.Sinks;
using NSubstitute.Extensions;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_confirmation_finds_failed_writes : given.a_page_job_step
{
    readonly BulkWindowHasFailedWrites _markedWindow = new();

    protected override Configuration.Jobs CreateJobsConfig() => new() { StepCheckpointBatchInterval = 3 };

    [Theory]
    [InlineData(6UL, null, 6UL)]
    [InlineData(6UL, 4UL, 6UL)]
    [InlineData(5UL, 5UL, 6UL)]
    public async Task should_record_the_named_partition_without_retrying_before_the_step_started(ulong start, ulong? checkpoint, ulong expectedStart)
    {
        ArrangeMarkedWindow(checkpoint, namesWrite: true, acknowledged: 7UL);
        _performState.StartEventSequenceNumber = start;

        await _jobStep.InvokePerformStep(_performState);

        await _observer.Received(1).PartitionFailed((Key)"A", (EventSequenceNumber)expectedStart, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(checkpoint is { } saved ? (EventSequenceNumber)saved : EventSequenceNumber.Unavailable);
    }

    [Fact]
    public async Task should_restart_other_partitions_at_the_unchanged_checkpoint()
    {
        ArrangeMarkedWindow(checkpoint: 5UL, namesWrite: true, acknowledged: 7UL);
        _performState.SkipFailedPartitions = true;
        var failedKeys = new List<Key>();
        _observer.GetFailedPartitionKeys().Returns(_ => Task.FromResult<IEnumerable<Key>>(failedKeys));
        _observer.When(observer => observer.PartitionFailed((Key)"A", (EventSequenceNumber)6UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling))
            .Do(_ => failedKeys.Add((Key)"A"));
        await _jobStep.InvokePerformStep(_performState);

        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(Task.FromResult(Windows()));
        _eventCursor.MoveNext().Returns(true, false);
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => ObserverSubscriberResult.Ok(call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber));
        _pageSubscriber.ClearReceivedCalls();
        await _jobStep.InvokePerformStep(_stateStorage.State);

        _startSequenceNumber.ShouldEqual((EventSequenceNumber)6UL);
        await _pageSubscriber.Received(1).OnNextPage(
            Arg.Is<IEnumerable<AppendedEvent>>(events => events.Select(e => e.Context.SequenceNumber.Value).SequenceEqual(new ulong[] { 6 })),
            Arg.Any<ObserverSubscriberContext>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_original_confirmation_error(bool recordingThrows)
    {
        ArrangeMarkedWindow(checkpoint: null, namesWrite: recordingThrows, acknowledged: EventSequenceNumber.Unavailable);
        if (recordingThrows)
        {
            _observer.PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling)
                .Returns(Task.FromException(new InvalidOperationException("Recording failure")));
        }

        var outcome = await _jobStep.InvokePerformStep(_performState);

        outcome.TryGetException(out var error).ShouldBeTrue();
        ReferenceEquals(error, _markedWindow).ShouldBeTrue();
        await _observer.Received(recordingThrows ? 1 : 0).PartitionFailed(
            Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    }

    [Fact]
    public async Task should_record_the_named_partition_when_a_collapsing_page_has_to_checkpoint()
    {
        ArrangeMarkedWindow(checkpoint: null, namesWrite: true, acknowledged: 7UL);
        _performState.StartEventSequenceNumber = 6UL;
        _observer.GetSubscription().Returns(new ObserverSubscription(
            "observer-id", _performState.ObserverKey, [], typeof(ICollapsingProjectionObserverSubscriber), SiloAddress.Zero));
        var subscriber = Substitute.For<ICollapsingProjectionObserverSubscriber>();
        subscriber.OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(7UL, "Bulk write failed") with { FailedPartition = (Key)"A", FailedAt = 8UL });
        _silo.AddProbe<ICollapsingProjectionObserverSubscriber>(_ => subscriber);

        var outcome = await _jobStep.InvokePerformStep(_performState);

        await AssertNamedFailureAtStepStart();
        outcome.TryGetException(out var error).ShouldBeTrue();
        ReferenceEquals(error, _markedWindow).ShouldBeTrue();
    }

    [Fact]
    public async Task should_record_the_named_partition_when_the_timer_found_the_marked_window_first()
    {
        ArrangeMarkedWindow(checkpoint: null, namesWrite: true, acknowledged: 7UL);
        _performState.StartEventSequenceNumber = 6UL;
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(async _ =>
            {
                // Leave progress pending on the activation and let the timer flush it before the answer arrives.
                await Task.Factory.StartNew(
                    async () =>
                    {
                        await _jobStep.ReportNewSuccessfullyHandledEvent(6UL);
                        await _silo.TimerRegistry.FireAllAsync();
                    },
                    CancellationToken.None,
                    TaskCreationOptions.None,
                    _jobStep.Run!.Activation).Unwrap();
                return ObserverSubscriberResult.Failed(7UL, "Bulk write failed") with { FailedPartition = (Key)"A", FailedAt = 8UL };
            });

        var outcome = await _jobStep.InvokePerformStep(_performState);

        await AssertNamedFailureAtStepStart();
        outcome.TryGetException(out var error).ShouldBeTrue();
        ReferenceEquals(error, _markedWindow).ShouldBeTrue();
    }

    async Task AssertNamedFailureAtStepStart()
    {
        _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldEqual(1);
        await _observer.Received(1).PartitionFailed((Key)"A", (EventSequenceNumber)6UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    }

    void ArrangeMarkedWindow(ulong? checkpoint, bool namesWrite, EventSequenceNumber acknowledged)
    {
        _performState.EventObservationState = EventObservationState.Initial;
        _performState.LastSuccessfullyHandledEventSequenceNumber = checkpoint is { } saved ? (EventSequenceNumber)saved : EventSequenceNumber.Unavailable;
        _eventCursor.Current.Returns([CreateEvent(6UL, "B"), CreateEvent(7UL, "A"), CreateEvent(8UL, "A")]);
        _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_ =>
            {
                var answer = ObserverSubscriberResult.Failed(acknowledged, "Bulk write failed");
                return namesWrite ? answer with { FailedPartition = (Key)"A", FailedAt = 8UL } : answer;
            });
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(
            Task.FromResult(Windows()),
            Task.FromException<IReadOnlyDictionary<SiloAddress, Guid[]>>(_markedWindow));
    }

    static IReadOnlyDictionary<SiloAddress, Guid[]> Windows() => new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [] };
}
