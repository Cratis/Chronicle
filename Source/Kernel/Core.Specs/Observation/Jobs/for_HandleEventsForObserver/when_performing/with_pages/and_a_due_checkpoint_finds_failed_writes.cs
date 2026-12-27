// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Sinks;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

public class and_a_due_checkpoint_finds_failed_writes : given.a_page_job_step
{
    protected override Configuration.Jobs CreateJobsConfig() => new() { StepCheckpointBatchInterval = 1 };

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task should_record_the_named_partition_once_unless_the_run_closed(bool page, bool closeRunDuringFlush)
    {
        _performState.EventObservationState = EventObservationState.Initial;
        _performState.StartEventSequenceNumber = 6UL;
        _eventCursor.Current.Returns([CreateEvent(6UL, page ? "B" : "A"), CreateEvent(7UL, "A"), CreateEvent(8UL, "A")]);
        var answer = ObserverSubscriberResult.Failed(7UL, "Bulk write failed") with { FailedPartition = (Key)"A", FailedAt = 8UL };
        if (page)
        {
            _pageSubscriber.Configure().OnNextPage(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(answer);
        }
        else
        {
            _observer.GetSubscription().Returns(new ObserverSubscription("observer-id", _performState.ObserverKey, [], typeof(given.ISomeObserverType), SiloAddress.Zero));
            _observerSubscriber.Configure().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(answer);
        }

        var markedWindow = new BulkWindowHasFailedWrites();
        _observerServiceClient.FlushAllFor(Arg.Any<ObserverDetails>(), false).Returns(
            _ => Task.FromResult<IReadOnlyDictionary<SiloAddress, Guid[]>>(new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [] }),
            _ =>
            {
                if (closeRunDuringFlush)
                {
                    _jobStep.Run!.Close();
                }

                return Task.FromException<IReadOnlyDictionary<SiloAddress, Guid[]>>(markedWindow);
            });

        var outcome = await _jobStep.InvokePerformStep(_performState);

        _observer.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IObserver.PartitionFailed)).ShouldEqual(closeRunDuringFlush ? 0 : 1);
        if (!closeRunDuringFlush)
        {
            await _observer.Received(1).PartitionFailed((Key)"A", (EventSequenceNumber)6UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
        }

        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
        outcome.TryGetException(out var error).ShouldBeTrue();
        ReferenceEquals(error, markedWindow).ShouldBeTrue();
    }
}
