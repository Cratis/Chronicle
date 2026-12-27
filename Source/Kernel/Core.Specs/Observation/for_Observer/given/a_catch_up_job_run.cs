// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The existing catch-up job fixture, wired to a real observer and a shared event sequence.
/// </summary>
public class a_catch_up_job_run : Jobs.for_CatchUpObserver.given.a_catch_up_observer_job
{
    /// <summary>
    /// Lets the job prepare its steps and register their partitions with the observer.
    /// </summary>
    /// <param name="observer">The observer that started the job.</param>
    /// <param name="jobId">The identifier the observer knows the job by.</param>
    /// <param name="request">The request the observer started the job with.</param>
    /// <param name="events">The events of the sequence.</param>
    /// <returns>What each step was asked to do.</returns>
    public async Task<HandleEventsForPartitionArguments[]> Prepare(IObserver observer, JobId jobId, CatchUpObserverRequest request, an_in_memory_event_sequence events)
    {
        events.Serve(_eventSequenceStorage);
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(call => CreateKeys(
            [.. events.Between(call.Arg<EventSequenceNumber>(), EventSequenceNumber.Max, null).Select(_ => (Key)_.Context.EventSourceId.Value).Distinct()]));
        _observer.RegisterCatchingUpPartitions(Arg.Any<JobId>(), Arg.Any<ulong?>(), Arg.Any<IEnumerable<Key>>(), Arg.Any<bool>(), Arg.Any<bool>())
            .Returns(call => observer.RegisterCatchingUpPartitions(jobId, call.ArgAt<ulong?>(1), call.ArgAt<IEnumerable<Key>>(2), call.ArgAt<bool>(3), call.ArgAt<bool>(4)));
        _request = request with { ObserverType = ObserverType.Reactor };

        await StartAndLetTheStepsCome();
        return [.. _job.PreparedSteps!.Select(_ => (HandleEventsForPartitionArguments)_.Request)];
    }

    /// <summary>
    /// Has the job ask the real observer which partitions it must leave out, rather than the substitute.
    /// </summary>
    /// <param name="observer">The observer that knows the partitions.</param>
    public void AskForFailedPartitions(IObserver observer) =>
        _observer.GetFailedPartitionKeys().Returns(_ => observer.GetFailedPartitionKeys());
}
