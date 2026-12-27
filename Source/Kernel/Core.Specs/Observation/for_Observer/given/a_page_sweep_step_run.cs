// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing partition page step fixture, wired to a real observer and a shared event sequence.
/// </summary>
public class a_page_sweep_step_run : Jobs.for_HandleEventsForObserver.given.a_partition_page_job_step
{
    /// <summary>
    /// Runs one sweep step.
    /// </summary>
    /// <param name="observer">The observer the step reports to.</param>
    /// <param name="subscription">The page subscription.</param>
    /// <param name="events">The events of the sequence.</param>
    /// <param name="arguments">What the job asked the step to do.</param>
    /// <param name="delivered">Collects what the subscriber is given.</param>
    /// <param name="failAfterFirstEvent">Whether reading fails once the first event has been delivered.</param>
    /// <returns>The result of the step.</returns>
    public async Task<JobStepResult> Run(
        IObserver observer,
        ObserverSubscription subscription,
        an_in_memory_event_sequence events,
        HandleEventsForObserverArguments arguments,
        List<AppendedEvent> delivered,
        bool failAfterFirstEvent = false)
    {
        var toRead = events.Between(arguments.StartEventSequenceNumber, arguments.EndEventSequenceNumber, null);
        _eventCursor.Current.Returns(failAfterFirstEvent ? [toRead[0]] : toRead);
        var reads = 0;
        _eventCursor.MoveNext().Returns(_ =>
        {
            if (reads++ == 0) return Task.FromResult(true);
            return failAfterFirstEvent
                ? Task.FromException<bool>(new InvalidOperationException("Reading the event sequence failed"))
                : Task.FromResult(false);
        });
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var batches = call.Arg<IReadOnlyList<ObserverPartitionBatch>>();
                delivered.AddRange(batches.SelectMany(_ => _.Events));
                return new ObserverPageResult(batches.ToDictionary(_ => _.Partition, _ => ObserverSubscriberResult.Ok(_.Events.Last().Context.SequenceNumber)));
            });

        _jobStep.SetupForTesting(observer, subscription);
        _performState.ObserverKey = arguments.ObserverKey;
        _performState.StartEventSequenceNumber = arguments.StartEventSequenceNumber;
        _performState.EndEventSequenceNumber = arguments.EndEventSequenceNumber;
        _performState.EventObservationState = arguments.EventObservationState;
        _performState.EventTypes = arguments.EventTypes;
        _performState.ReaderScope = arguments.ReaderScope;
        _performState.SkipFailedPartitions = arguments.SkipFailedPartitions;

        var result = await _jobStep.InvokePerformStep(_performState);
        return result.Match(_ => _, exception => throw exception);
    }
}
