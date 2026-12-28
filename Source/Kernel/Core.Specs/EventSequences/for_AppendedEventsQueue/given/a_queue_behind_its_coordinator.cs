// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.ObserverRouting;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Options;
using Orleans.TestKit;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.given;

/// <summary>
/// A real queue that gets its batches the way the event sequence hands them over, through <see cref="AppendedEventsQueues"/>.
/// </summary>
public class a_queue_behind_its_coordinator : a_queue_verifying_live_gaps
{
    protected AppendedEventsQueues _queues;

    protected void ObserverIsAt(ulong nextSequenceNumber) =>
        _observer.GetState().Returns(new ObserverState { NextEventSequenceNumber = nextSequenceNumber, RunningState = ObserverRunningState.Active });

    protected async Task HandOver(params AppendedEvent[] events)
    {
        await _queues.Enqueue(events);
        await _queue.AwaitQueueDepletion(500, 10);
    }

    /// <summary>
    /// Starts a new activation of the coordinator, which knows nothing about the batches handed over before it.
    /// </summary>
    /// <param name="queue">The queue the coordinator hands its batches to; the real queue when it is not given.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task StartCoordinatorAgain(IAppendedEventsQueue? queue = null)
    {
        var silo = new TestKitSilo();
        silo.AddService<IOptions<ChronicleOptions>>(Options.Create(new ChronicleOptions { Events = new Configuration.Events { Queues = 1 } }));
        silo.AddService(Substitute.For<IObservers>());
        silo.AddProbe<IAppendedEventsQueue>(_ => queue ?? _queue);
        _queues = await silo.CreateGrainAsync<AppendedEventsQueues>(new EventSequenceKey(_eventSequence, EventStore, Namespace).ToString());
    }

    Task Establish() => StartCoordinatorAgain();
}
