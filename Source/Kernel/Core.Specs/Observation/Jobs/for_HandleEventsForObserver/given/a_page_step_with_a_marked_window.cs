// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;

public class a_page_step_with_a_marked_window : a_page_job_step
{
    protected readonly BulkWindowHasFailedWrites _markedWindow = new();

    protected override Configuration.Jobs CreateJobsConfig() => new() { StepCheckpointBatchInterval = 3 };

    protected void ArrangeMarkedWindow(ulong? checkpoint, bool namesWrite, EventSequenceNumber acknowledged)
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

    protected static IReadOnlyDictionary<SiloAddress, Guid[]> Windows() => new Dictionary<SiloAddress, Guid[]> { [SiloAddress.Zero] = [] };
}
