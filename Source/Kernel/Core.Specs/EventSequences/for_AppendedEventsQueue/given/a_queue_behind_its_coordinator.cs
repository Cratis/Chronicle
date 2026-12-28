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
    readonly TestKitSilo _silo = new();
    protected AppendedEventsQueues _queues;

    protected void ObserverIsAt(ulong nextSequenceNumber) =>
        _observer.GetState().Returns(new ObserverState { NextEventSequenceNumber = nextSequenceNumber, RunningState = ObserverRunningState.Active });

    protected async Task HandOver(params AppendedEvent[] events)
    {
        await _queues.Enqueue(events);
        await _queue.AwaitQueueDepletion(500, 10);
    }

    async Task Establish()
    {
        _silo.AddService<IOptions<ChronicleOptions>>(Options.Create(new ChronicleOptions { Events = new Configuration.Events { Queues = 1 } }));
        _silo.AddService(Substitute.For<IObservers>());
        _silo.AddProbe<IAppendedEventsQueue>(_ => _queue);
        _queues = await _silo.CreateGrainAsync<AppendedEventsQueues>(new EventSequenceKey(_eventSequence, EventStore, Namespace).ToString());
    }
}
