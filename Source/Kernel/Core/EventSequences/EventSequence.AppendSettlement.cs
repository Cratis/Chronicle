// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    bool _appendTailUncertain;

    static bool MatchesAppend(AppendedEvent stored, EventToAppendToStorage attempted) =>
        MatchesIdentity(stored, attempted) && MatchesContentHash(stored, attempted);

    static bool MatchesIdentity(AppendedEvent stored, EventToAppendToStorage attempted) =>
        stored.Context.SequenceNumber == attempted.SequenceNumber &&
        stored.Context.CorrelationId == attempted.CorrelationId &&
        stored.Context.EventType.Id == attempted.EventType.Id &&
        stored.Context.EventSourceId == attempted.EventSourceId;

    static bool MatchesContentHash(AppendedEvent stored, EventToAppendToStorage attempted) =>
        stored.GenerationalHashes.TryGetValue((int)attempted.EventType.Generation.Value, out var hash) &&
        hash is not null && hash != EventHash.NotSet &&
        attempted.ContentHashes.TryGetValue(attempted.EventType.Generation, out var submitted) &&
        hash == submitted;

    async Task RefreshUncertainAppendTail()
    {
        if (!_appendTailUncertain) return;
        var tail = await EventSequenceStorage.GetTailSequenceNumber();
        if (tail != EventSequenceNumber.Unavailable && tail >= State.SequenceNumber)
        {
            var first = State.SequenceNumber;
            using var cursor = await EventSequenceStorage.GetRange(first, tail);
            var adoptedTails = await ReadAdoptedTails(cursor);
            MarkConstraintIndexGap(first);
            AdoptTails(adoptedTails);
            State.SequenceNumber = tail.Next();
            RequestSpillToCatchup();
        }
        _appendTailUncertain = false;
    }

    async Task<Dictionary<EventTypeId, EventSequenceNumber>> ReadAdoptedTails(IEventCursor cursor)
    {
        var adoptedTails = new Dictionary<EventTypeId, EventSequenceNumber>();
        while (await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                var context = @event.Context;
                if (!adoptedTails.TryGetValue(context.EventType.Id, out var previous) || previous < context.SequenceNumber)
                    adoptedTails[context.EventType.Id] = context.SequenceNumber;
            }
        }
        return adoptedTails;
    }

    void AdoptTails(Dictionary<EventTypeId, EventSequenceNumber> adoptedTails)
    {
        foreach (var (type, number) in adoptedTails)
        {
            if (!State.TailSequenceNumberPerEventType.TryGetValue(type, out var previous) || previous < number)
                State.TailSequenceNumberPerEventType[type] = number;
        }
    }

    void MarkAppendOutcomeUnknown(EventSequenceNumber first)
    {
        _appendTailUncertain = true;
        MarkConstraintIndexGap(first);
        RequestSpillToCatchup();
        _metrics?.AppendOutcomeUnknown();
        logger.AppendOutcomeUnknown(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, first);
    }

    async Task<List<AppendedEvent>?> ReadBackAppend(List<EventToAppendToStorage> attempted)
    {
        if (attempted.Count == 0) return [];
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            using var cursor = await EventSequenceStorage.ReadBackAppend(attempted[0].SequenceNumber, attempted[^1].SequenceNumber, deadline.Token).WaitAsync(deadline.Token);
            List<AppendedEvent> stored = [];
            while (await cursor.MoveNext().WaitAsync(deadline.Token))
            {
                stored.AddRange(cursor.Current);
                if (stored.Count > attempted.Count) return null;
            }
            if (stored.Count != attempted.Count) return null;
            stored.Sort((left, right) => left.Context.SequenceNumber.CompareTo(right.Context.SequenceNumber));
            if (!stored.Zip(attempted).All(pair => MatchesAppend(pair.First, pair.Second))) return null;
            return await HoldsOwnIdentities(attempted, deadline.Token) ? stored : null;
        }
        catch (Exception)
        {
            // A failed or timed-out probe cannot establish absence, even when it read no events.
            return null;
        }
    }

    async Task<bool> HoldsOwnIdentities(List<EventToAppendToStorage> attempted, CancellationToken cancellationToken)
    {
        // Another append can have stored an equal event in the slot, also under the same identity but with another intent.
        // Our own write stores our fingerprint unchanged. Anything else is left to the comparison of the two intents.
        var identified = attempted.Where(_ => _.Identity is not null).ToList();
        if (identified.Count == 0) return true;
        var stored = await PublicationStorage.TryGetPublications(identified.Select(_ => _.Identity!.Id)).WaitAsync(cancellationToken);
        return identified.TrueForAll(@event =>
            stored.TryGetValue(@event.Identity!.Id, out var publication) &&
            publication.SequenceNumber == @event.SequenceNumber &&
            string.Equals(publication.Fingerprint, @event.Identity.Fingerprint, StringComparison.Ordinal));
    }

    async Task CompleteConfirmedAppend(
        List<AppendedEvent> events,
        IEnumerable<(Events.Constraints.ConstraintValidationContext Context, EventSequenceNumber SequenceNumber)> updates)
    {
        try
        {
            foreach (var @event in events)
            {
                var context = @event.Context;
                if (!State.TailSequenceNumberPerEventType.TryGetValue(context.EventType.Id, out var tail) || tail < context.SequenceNumber)
                    State.TailSequenceNumberPerEventType[context.EventType.Id] = context.SequenceNumber;
            }
            await CompleteDurableAppend(events, updates);
            await NotifyRehearsalsOfAppends();
            logger.AppendManyReceived(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, events.Count);
            foreach (var @event in events) _metrics?.AppendedEvent(@event.Context.EventType.Id);
        }
        catch (Exception error)
        {
            // The commit is known. A post-commit fault must not escape to an append failure handler.
            MarkConstraintIndexGap(events[0].Context.SequenceNumber);
            logger.ErrorAppendingMany(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, error);
            RequestSpillToCatchup();
        }
    }
}
