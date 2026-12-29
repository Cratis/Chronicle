// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    static readonly TimeSpan _takenSlotsReadInterval = TimeSpan.FromMilliseconds(50);

    bool _appendTailUncertain;

    /// <summary>
    /// Tells who stored the events in the slots an append found taken.
    /// </summary>
    enum TakenSlotsOwner
    {
        /// <summary>It could not be established, so appending again could store the events twice.</summary>
        Unknown = 0,

        /// <summary>Another append stored them, and this append stored nothing.</summary>
        AnotherAppend = 1,

        /// <summary>This append stored them, but its acknowledgment was lost.</summary>
        ThisAppend = 2
    }

    /// <summary>
    /// Matches a stored event with the one this append submitted. Every path that has to recognize its own events uses this.
    /// </summary>
    /// <param name="stored">The event found in storage.</param>
    /// <param name="attempted">The event as it was submitted.</param>
    /// <returns>True when the stored event is the submitted one, false otherwise.</returns>
    /// <remarks>
    /// Two appends that agree on all of this, including a caller-supplied occurrence, cannot be told apart. Only an idempotency key does that.
    /// </remarks>
    static bool MatchesAppend(AppendedEvent stored, EventToAppendToStorage attempted) =>
        MatchesSubmission(stored, attempted) && MatchesRouting(stored, attempted) && MatchesContentHash(stored, attempted);

    /// <summary>
    /// Matches the submission without its details. The occurrence tells it from an equal event another writer appended in the
    /// same correlation. Storage may keep fewer fractional digits, so it is compared within a millisecond.
    /// </summary>
    /// <param name="stored">The event found in storage.</param>
    /// <param name="attempted">The event as it was submitted.</param>
    /// <returns>True when the stored event can only be the submitted one or one that cannot be told from it, false when it is another.</returns>
    static bool MatchesSubmission(AppendedEvent stored, EventToAppendToStorage attempted) =>
        stored.Context.SequenceNumber == attempted.SequenceNumber &&
        stored.Context.CorrelationId == attempted.CorrelationId &&
        stored.Context.EventType.Id == attempted.EventType.Id &&
        stored.Context.EventSourceId == attempted.EventSourceId &&
        (stored.Context.Occurred - attempted.Occurred).Duration() <= TimeSpan.FromMilliseconds(1);

    static bool MatchesContentHash(AppendedEvent stored, EventToAppendToStorage attempted) =>
        stored.GenerationalHashes.TryGetValue((int)attempted.EventType.Generation.Value, out var hash) &&
        hash is not null && hash != EventHash.NotSet &&
        attempted.ContentHashes.TryGetValue(attempted.EventType.Generation, out var submitted) &&
        hash == submitted;

    /// <summary>
    /// Matches what the content hash does not cover. Named tags and the event source name are left out, because a single append
    /// does not carry them here.
    /// </summary>
    /// <param name="stored">The event found in storage.</param>
    /// <param name="attempted">The event as it was submitted.</param>
    /// <returns>True when the stored event has the submitted routing, subject and tags, false otherwise.</returns>
    static bool MatchesRouting(AppendedEvent stored, EventToAppendToStorage attempted) =>
        SameValue(stored.Context.EventSourceType?.Value, attempted.EventSourceType?.Value) &&
        SameValue(stored.Context.EventStreamType?.Value, attempted.EventStreamType?.Value) &&
        SameValue(stored.Context.EventStreamId?.Value, attempted.EventStreamId?.Value) &&
        SubjectOf(stored.Context.Subject, attempted.EventSourceId) == SubjectOf(attempted.Subject, attempted.EventSourceId) &&
        (stored.Context.Tags ?? []).Select(tag => tag.Value).SequenceEqual((attempted.Tags ?? []).Select(tag => tag.Value), StringComparer.Ordinal);

    static bool SameValue(string? left, string? right) =>
        string.Equals(left ?? string.Empty, right ?? string.Empty, StringComparison.Ordinal);

    /// <summary>Storage reads an unset subject back as the event source.</summary>
    /// <param name="subject">The subject, if any.</param>
    /// <param name="eventSourceId">The event source of the event.</param>
    /// <returns>The value that identifies the subject.</returns>
    static string SubjectOf(Subject? subject, EventSourceId eventSourceId) => subject?.IsSet == true ? subject.Value : eventSourceId.Value;

    static TakenSlotsOwner OwnerOf(List<AppendedEvent> stored, List<EventToAppendToStorage> attempted)
    {
        if (!stored.Exists(@event => attempted.Exists(submitted => MatchesSubmission(@event, submitted)))) return TakenSlotsOwner.AnotherAppend;
        return stored.Count == attempted.Count && stored.Zip(attempted).All(pair => MatchesAppend(pair.First, pair.Second))
            ? TakenSlotsOwner.ThisAppend
            : TakenSlotsOwner.Unknown;
    }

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

    /// <summary>
    /// Finds out who holds the slots storage reported as taken. Storage can retry a write whose acknowledgment was lost and
    /// then collide with the events of that same write.
    /// </summary>
    /// <param name="attempted">The events that were submitted, with the numbers they were submitted with.</param>
    /// <returns>The owner, and the stored events when this append is the owner.</returns>
    /// <remarks>
    /// A committed read can trail the write that took the slots, so empty slots are read again until the deadline.
    /// </remarks>
    async Task<(TakenSlotsOwner Owner, List<AppendedEvent> Stored)> FindOwnerOfTakenSlots(List<EventToAppendToStorage> attempted)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            while (true)
            {
                using var cursor = await EventSequenceStorage.ReadBackAppend(attempted[0].SequenceNumber, attempted[^1].SequenceNumber, deadline.Token).WaitAsync(deadline.Token);
                List<AppendedEvent> stored = [];
                while (await cursor.MoveNext().WaitAsync(deadline.Token)) stored.AddRange(cursor.Current);
                deadline.Token.ThrowIfCancellationRequested();
                if (stored.Count > 0)
                {
                    stored.Sort((left, right) => left.Context.SequenceNumber.CompareTo(right.Context.SequenceNumber));
                    var owner = OwnerOf(stored, attempted);
                    if (owner == TakenSlotsOwner.ThisAppend && !await HoldsOwnIdentities(attempted, deadline.Token)) owner = TakenSlotsOwner.Unknown;
                    return (owner, stored);
                }

                // The deadline runs on real time, so the wait must too.
                await Task.Delay(_takenSlotsReadInterval, TimeProvider.System, deadline.Token);
            }
        }
        catch (Exception)
        {
            // A failed or timed-out read cannot establish that this append stored nothing.
            return (TakenSlotsOwner.Unknown, []);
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
