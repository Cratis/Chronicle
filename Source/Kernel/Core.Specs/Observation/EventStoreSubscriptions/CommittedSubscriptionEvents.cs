// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

internal sealed class CommittedSubscriptionEvents
{
    readonly IEventSequenceStorage _sequence = Substitute.For<IEventSequenceStorage>();
    readonly List<AppendedEvent> _events = [];
    readonly Dictionary<EventSequenceNumber, object> _content = [];
    readonly Dictionary<EventStoreSubscriptionId, EventStoreSubscriptionDefinition> _definitions = [];
    EventSequenceMutationEpoch _epoch = 0UL;

    internal CommittedSubscriptionEvents(IEventStoreStorage store, EventStoreName name)
    {
        store.GetNamespace(EventStoreNamespaceName.Default).GetEventSequence(EventSequenceId.System).Returns(_sequence);
        _sequence.GetState().Returns(_ => new EventSequenceState { MutationEpoch = _epoch });
        _sequence.GetTailSequenceNumber().Returns(_ => _events.LastOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.BeforeFirst);
        _sequence.GetWindow(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), 1, true, Arg.Any<EventSourceId?>(), eventTypes: Arg.Any<IEnumerable<EventType>?>())
            .Returns(call => Cursor(Through((EventSequenceNumber)call[1], (EventSourceId?)call[4], call.Arg<IEnumerable<EventType>?>()).TakeLast(1)));
        _sequence.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<IEnumerable<EventType>?>())
            .Returns(call => FailRead ? throw new InvalidOperationException("Cannot read lifecycle.") : Cursor(Through((EventSequenceNumber)call[1], (EventSourceId?)call[2], call.Arg<IEnumerable<EventType>?>())));

        Serializer.Deserialize(Arg.Any<AppendedEvent>()).Returns(call => _content[call.Arg<AppendedEvent>().Context.SequenceNumber]);
        Store = store.EventStoreSubscriptions;
        Store.GetAll().Returns(_ => _definitions.Values.ToArray());
        Store.Get(Arg.Any<EventStoreSubscriptionId>()).Returns(call =>
        {
            OnGet?.Invoke();
            return _definitions.GetValueOrDefault(call.Arg<EventStoreSubscriptionId>());
        });
        Store.Save(Arg.Any<EventStoreSubscriptionDefinition>()).Returns(call =>
        {
            var definition = call.Arg<EventStoreSubscriptionDefinition>();
            _definitions[definition.Identifier] = definition;
            OnSave?.Invoke(definition);
            return Task.CompletedTask;
        });
        Store.Delete(Arg.Any<EventStoreSubscriptionId>()).Returns(call =>
        {
            _definitions.Remove(call.Arg<EventStoreSubscriptionId>());
            return Task.CompletedTask;
        });
        Name = name;
    }

    internal IEventSerializer Serializer { get; } = Substitute.For<IEventSerializer>();
    internal IEventStoreSubscriptionDefinitionsStorage Store { get; }
    internal EventStoreName Name { get; }
    internal Action<EventStoreSubscriptionDefinition>? OnSave { get; set; }
    internal Action? OnGet { get; set; }
    internal bool FailRead { get; set; }

    internal int SystemSequenceReads => _sequence.ReceivedCalls().Count();

    internal IEnumerable<EventSourceId?> HistoryReadScopes => _sequence.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(IEventSequenceStorage.GetRange))
        .Select(call => (EventSourceId?)call.GetArguments()[2]);

    internal IEnumerable<(EventSourceId? Source, IEnumerable<EventType>? Types)> HistoryReadTypes => _sequence.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(IEventSequenceStorage.GetRange))
        .Select(call => ((EventSourceId?)call.GetArguments()[2], (IEnumerable<EventType>?)call.GetArguments()[3]));

    internal EventSequenceNumber Commit(EventStoreSubscriptionDefinition definition) => Commit(definition.Identifier, new EventStoreSubscriptionAdded(definition.SourceEventStore, definition.EventTypes)
    {
        GenerationDelivery = definition.GenerationDelivery,
        NamedTags = definition.NamedTags.Select(tag => new EventStoreSubscriptionTag(tag.Name.Value, tag.Value)).ToArray()
    });

    internal EventSequenceNumber Commit(EventStoreSubscriptionId id, object value, EventSequenceNumber? sequence = null)
    {
        var number = sequence ?? (_events.Count == 0 ? EventSequenceNumber.First : new EventSequenceNumber(_events[^1].Context.SequenceNumber.Value + 1));
        var @event = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(value.GetType().GetEventType(), number);
        _events.Add(@event with { Context = @event.Context with { EventStore = Name, Namespace = EventStoreNamespaceName.Default, EventSourceId = id.Value } });
        _content[number] = value;
        return number;
    }

    internal void Redact(EventSequenceNumber number)
    {
        var marker = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new(GlobalEventTypes.Redaction, 1), number);
        var index = _events.FindIndex(@event => @event.Context.SequenceNumber == number);
        var original = _events[index];
        ((IDictionary<string, object?>)marker.Content)[RedactionEventContent.OriginalEventTypeField] = original.Context.EventType.Id.Value;
        _events[index] = marker with { Context = original.Context with { EventType = marker.Context.EventType } };
        _epoch = _epoch.End();
    }

    IEnumerable<AppendedEvent> Through(EventSequenceNumber tail, EventSourceId? source, IEnumerable<EventType>? types)
    {
        var typeIds = types?.Select(type => type.Id).ToHashSet();
        return _events.Where(e => e.Context.SequenceNumber <= tail
            && (source is null || e.Context.EventSourceId == source)
            && typeIds?.Contains(e.Context.EventType.Id) != false);
    }

    static IEventCursor Cursor(IEnumerable<AppendedEvent> events)
    {
        var cursor = Substitute.For<IEventCursor>();
        var page = events.ToArray();
        cursor.Current.Returns(page);
        cursor.MoveNext().Returns(page.Length > 0, false);
        return cursor;
    }
}
