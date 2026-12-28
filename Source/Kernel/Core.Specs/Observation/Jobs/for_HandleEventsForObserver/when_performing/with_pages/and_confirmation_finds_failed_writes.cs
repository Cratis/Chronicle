// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_confirmation_finds_failed_writes : given.a_page_step_with_a_marked_window
{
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
}
