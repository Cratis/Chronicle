// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The events of one event sequence, shared by everything that reads it in a spec that composes an observer with its jobs.
/// </summary>
public class an_in_memory_event_sequence
{
    readonly List<AppendedEvent> _events = [];
    readonly HashSet<EventSequenceNumber> _redacted = [];

    public EventSequenceNumber Tail => _events.Count == 0 ? EventSequenceNumber.Unavailable : _events.Max(_ => _.Context.SequenceNumber)!;

    public AppendedEvent Append(ulong sequenceNumber, EventSourceId eventSourceId)
    {
        var appended = AppendedEvent.EmptyWithEventSequenceNumber(sequenceNumber);
        appended = appended with { Context = appended.Context with { EventSourceId = eventSourceId } };
        _events.Add(appended);
        return appended;
    }

    public void Redact(ulong sequenceNumber) => _redacted.Add(sequenceNumber);

    public AppendedEvent At(EventSequenceNumber sequenceNumber) => _events.Single(_ => _.Context.SequenceNumber == sequenceNumber);

    public AppendedEvent[] Between(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId) => _events
        .Where(_ => !_redacted.Contains(_.Context.SequenceNumber))
        .Where(_ => _.Context.SequenceNumber >= start && _.Context.SequenceNumber <= end)
        .Where(_ => eventSourceId is null || !eventSourceId.IsSpecified || _.Context.EventSourceId == eventSourceId)
        .OrderBy(_ => _.Context.SequenceNumber.Value)
        .ToArray();

    public EventSequenceNumber NextFrom(EventSequenceNumber start, EventSourceId? eventSourceId) =>
        Between(start, EventSequenceNumber.Max, eventSourceId).FirstOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;

    public void Serve(IEventSequenceStorage storage)
    {
        storage.GetNextSequenceNumberGreaterOrEqualThan(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<EventSourceId?>())
            .Returns(call => Task.FromResult(NextFrom(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSourceId?>(2))));
        storage.GetTailSequenceNumber(Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>(), Arg.Any<EventSourceType>(), Arg.Any<EventStreamId>(), Arg.Any<EventStreamType>())
            .Returns(_ => Task.FromResult(Tail));
        storage.GetEventAt(Arg.Any<EventSequenceNumber>())
            .Returns(call => Task.FromResult(At(call.ArgAt<EventSequenceNumber>(0))));
    }
}
