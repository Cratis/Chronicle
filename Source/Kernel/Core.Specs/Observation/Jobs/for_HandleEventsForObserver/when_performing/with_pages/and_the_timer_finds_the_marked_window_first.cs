// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_the_timer_finds_the_marked_window_first : given.a_failed_page_starting_at_the_marked_window
{
    void Establish() => _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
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

    async Task Because() => _outcome = await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_one_failure() => _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldEqual(1);

    [Fact] async Task should_record_the_named_partition_at_the_start_of_the_step() =>
        await _observer.Received(1).PartitionFailed((Key)"A", (EventSequenceNumber)6UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);

    [Fact] void should_leave_the_checkpoint_alone() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_keep_the_original_confirmation_error() => FailedWithTheMarkedWindow().ShouldBeTrue();
}
