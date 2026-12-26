// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.with_all_event_types.given;

public class a_wildcard_replay : for_HandleEventsForPartition.given.a_performing_job_step
{
    protected static readonly EventType _knownType = new("known", EventTypeGeneration.First);
    protected static readonly EventType _newType = new("new", EventTypeGeneration.First);

    protected readonly List<EventSequenceNumber> _delivered = [];
    protected readonly List<(EventSequenceNumber Start, EventType[] Types)> _ranges = [];
    protected int? _registerOnBatch;
    protected bool _registered;
    protected bool _succeeded;
    protected HandleEventsForPartitionResult _result;

    static AppendedEvent CreateEvent(EventSequenceNumber position, EventType type) =>
        AppendedEvent.EmptyWithEventSequenceNumber(position) with
        {
            Context = EventContext.Empty with { SequenceNumber = position, EventType = type }
        };

    protected async Task PerformStep()
    {
        var performed = await _jobStep.InvokePerformStep(_performState);
        _succeeded = performed.TryGetResult(out var stepResult) && !stepResult.TryGetError(out _);
        if (_succeeded) stepResult!.TryGetFullResult(out _result, out _, new JsonSerializerOptions());
    }

    protected void RecordDelivery(IObserverSubscriber subscriber) =>
        subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var events = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                _delivered.AddRange(events.Select(@event => @event.Context.SequenceNumber));
                return Task.FromResult(ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber));
            });

    void Establish()
    {
        _performState.StartEventSequenceNumber = 5UL;
        _performState.EventObservationState = EventObservationState.Replay;
        _observer.GetEventTypes().Returns(EventTypeSet.From([_knownType]));
        RecordDelivery(_observerSubscriber);

        var schema = new JsonSchema();
        IEnumerable<EventTypeSchema> initial = [new(_knownType, EventTypeOwner.Server, EventTypeSource.Code, schema)];
        IEnumerable<EventTypeSchema> expanded = [.. initial, new(_newType, EventTypeOwner.Server, EventTypeSource.Code, schema)];
        _eventTypesStorage.GetLatestForAllEventTypes().Returns(_ => Task.FromResult(_registered ? expanded : initial));

        var first = CreateEvent(10UL, _knownType);
        var added = CreateEvent(20UL, _newType);
        var last = CreateEvent(30UL, _knownType);
        var batch = 0;
        _eventCursor.MoveNext().Returns(_ =>
        {
            batch++;
            _registered |= batch == _registerOnBatch;
            return Task.FromResult(batch <= 2);
        });
        _eventCursor.Current.Returns(_ => batch == 1 ? [first] : [last]);

        var sequenceStorage = _storage.GetEventStore(_performState.ObserverKey.EventStore)
            .GetNamespace(_performState.ObserverKey.Namespace)
            .GetEventSequence(_performState.ObserverKey.EventSequenceId);
        sequenceStorage.GetRange(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSourceId?>(),
            Arg.Any<IEnumerable<EventType>?>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<CancellationToken>()).Returns(call =>
            {
                var start = call.ArgAt<EventSequenceNumber>(0);
                var types = call.ArgAt<IEnumerable<EventType>>(3).ToArray();
                _ranges.Add((start, types));
                if (_ranges.Count == 1) return Task.FromResult(_eventCursor);

                var reopened = Substitute.For<IEventCursor>();
                var remaining = new[] { first, added, last }
                    .Where(@event => @event.Context.SequenceNumber >= start && types.Contains(@event.Context.EventType))
                    .ToArray();
                var read = false;
                reopened.Current.Returns(remaining);
                reopened.MoveNext().Returns(_ =>
                {
                    if (read) return Task.FromResult(false);
                    read = true;
                    return Task.FromResult(remaining.Length > 0);
                });
                return Task.FromResult(reopened);
            });
    }
}
