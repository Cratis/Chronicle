// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// Represents the <see cref="IEventSequenceStorage"/> of the event log of a branch, read as one sequence: the origin's
/// event log up to the fork point, then the branch's own events, which are numbered after the fork point.
/// </summary>
/// <param name="own">The <see cref="IEventSequenceStorage"/> holding the branch's own events.</param>
/// <param name="origin">The <see cref="IEventSequenceStorage"/> of the origin's event log: main's, or the rehearsal's.</param>
/// <param name="forkPoint">Gets the fork point of the branch, or null when the branch is no longer open and only its own events are read.</param>
/// <param name="rememberForkPoint">Whether a fork point found is kept; false when it can change, as a rehearsal's does when it is merged and used again.</param>
/// <remarks>
/// <para>
/// Everything that reads events by position, by event source or by event type reads through to the origin up to the
/// fork point: cursors, single events, tails and heads, last instances and counts. Writes - appends, redactions,
/// revisions and the state of the sequence - only ever reach the branch's own events.
/// </para>
/// <para>
/// Queries made for browsing - pages, their counts and histograms - only cover the branch's own events.
/// </para>
/// </remarks>
public partial class BranchEventSequenceStorage(
    IEventSequenceStorage own,
    IEventSequenceStorage origin,
    Func<Task<EventSequenceNumber?>> forkPoint,
    bool rememberForkPoint = true) : IBranchEventSequenceStorage
{
    Task<EventSequenceNumber?>? _forkPoint;

    /// <summary>
    /// Gets the <see cref="IEventSequenceStorage"/> holding the branch's own events.
    /// </summary>
    protected IEventSequenceStorage Own => own;

    /// <inheritdoc/>
    public Task<EventCount> GetCount(EventSequenceNumber? lastEventSequenceNumber = null, IEnumerable<EventType>? eventTypes = null, IEnumerable<Tag>? tags = null) =>
        WithFork(
            () => own.GetCount(lastEventSequenceNumber, eventTypes, tags),
            async fork =>
            {
                var types = eventTypes?.ToArray();
                var tagged = tags?.ToArray();
                var upTo = lastEventSequenceNumber is { } last && last.Value < fork.Value ? last : fork;
                var fromOrigin = await origin.GetCount(upTo, types, tagged);
                var fromOwn = await own.GetCount(lastEventSequenceNumber, types, tagged);
                return new EventCount(fromOrigin.Value + fromOwn.Value);
            });

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetHeadSequenceNumber(IEnumerable<EventType>? eventTypes = null, EventSourceId? eventSourceId = null) =>
        WithFork(
            () => own.GetHeadSequenceNumber(eventTypes, eventSourceId),
            async fork =>
            {
                var types = eventTypes?.ToArray();
                var head = await origin.GetHeadSequenceNumber(types, eventSourceId);
                return IsUpTo(head, fork) ? head : await own.GetHeadSequenceNumber(types, eventSourceId);
            });

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetTailSequenceNumber(
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null,
        EventSourceType? eventSourceType = null,
        EventStreamId? eventStreamId = null,
        EventStreamType? eventStreamType = null) =>
        WithFork(
            () => own.GetTailSequenceNumber(eventTypes, eventSourceId, eventSourceType, eventStreamId, eventStreamType),
            async fork =>
            {
                var types = eventTypes?.ToArray();
                var tail = await own.GetTailSequenceNumber(types, eventSourceId, eventSourceType, eventStreamId, eventStreamType);
                return tail.IsActualValue ? tail : await OriginTail(fork, types, eventSourceId, eventSourceType, eventStreamId, eventStreamType);
            });

    /// <inheritdoc/>
    public Task<TailEventSequenceNumbers> GetTailSequenceNumbers(IEnumerable<EventType> eventTypes) =>
        WithFork(
            () => own.GetTailSequenceNumbers(eventTypes),
            async fork =>
            {
                var types = eventTypes.ToArray();
                var tails = await own.GetTailSequenceNumbers(types);
                return tails with
                {
                    Tail = tails.Tail.IsActualValue ? tails.Tail : fork,
                    TailForEventTypes = tails.TailForEventTypes.IsActualValue ? tails.TailForEventTypes : await OriginTail(fork, types)
                };
            });

    /// <inheritdoc/>
    public Task<IImmutableDictionary<EventType, EventSequenceNumber>> GetTailSequenceNumbersForEventTypes(IEnumerable<EventType> eventTypes) =>
        WithFork(
            () => own.GetTailSequenceNumbersForEventTypes(eventTypes),
            async fork =>
            {
                var types = eventTypes.ToArray();
                var tails = await own.GetTailSequenceNumbersForEventTypes(types);
                var combined = ImmutableDictionary.CreateBuilder<EventType, EventSequenceNumber>();
                foreach (var type in types)
                {
                    combined[type] = tails.TryGetValue(type, out var tail) && tail.IsActualValue ? tail : await OriginTail(fork, [type]);
                }

                return (IImmutableDictionary<EventType, EventSequenceNumber>)combined.ToImmutable();
            });

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetNextSequenceNumberGreaterOrEqualThan(EventSequenceNumber sequenceNumber, IEnumerable<EventType>? eventTypes = null, EventSourceId? eventSourceId = null) =>
        WithFork(
            () => own.GetNextSequenceNumberGreaterOrEqualThan(sequenceNumber, eventTypes, eventSourceId),
            async fork =>
            {
                var types = eventTypes?.ToArray();
                if (IsUpTo(sequenceNumber, fork))
                {
                    var next = await origin.GetNextSequenceNumberGreaterOrEqualThan(sequenceNumber, types, eventSourceId);
                    if (IsUpTo(next, fork))
                    {
                        return next;
                    }
                }

                return await own.GetNextSequenceNumberGreaterOrEqualThan(sequenceNumber, types, eventSourceId);
            });

    /// <inheritdoc/>
    public Task<bool> HasEventsFor(EventSourceId eventSourceId) =>
        WithFork(
            () => own.HasEventsFor(eventSourceId),
            async fork =>
                await own.HasEventsFor(eventSourceId) ||
                IsUpTo(await origin.GetNextSequenceNumberGreaterOrEqualThan(EventSequenceNumber.First, null, eventSourceId), fork));

    /// <inheritdoc/>
    public Task<Catch<Option<AppendedEvent>>> TryGetLastEventBefore(EventTypeId eventTypeId, EventSourceId eventSourceId, EventSequenceNumber currentSequenceNumber) =>
        WithFork(
            () => own.TryGetLastEventBefore(eventTypeId, eventSourceId, currentSequenceNumber),
            async fork =>
            {
                if (!IsUpTo(currentSequenceNumber, fork))
                {
                    var mine = await own.TryGetLastEventBefore(eventTypeId, eventSourceId, currentSequenceNumber);
                    if (mine.Match(found => found.TryGetValue(out _), _ => true))
                    {
                        return mine;
                    }
                }

                var before = IsUpTo(currentSequenceNumber, fork) ? currentSequenceNumber : fork.Next();
                return await origin.TryGetLastEventBefore(eventTypeId, eventSourceId, before);
            });

    /// <inheritdoc/>
    public Task<AppendedEvent> GetEventAt(EventSequenceNumber sequenceNumber) =>
        WithFork(
            () => own.GetEventAt(sequenceNumber),
            fork => IsUpTo(sequenceNumber, fork) ? origin.GetEventAt(sequenceNumber) : own.GetEventAt(sequenceNumber));

    /// <inheritdoc/>
    public Task<IReadOnlyList<StoredEventMetadata>> GetMetadataAt(IEnumerable<EventSequenceNumber> sequenceNumbers, CancellationToken cancellationToken = default) =>
        WithFork<IReadOnlyList<StoredEventMetadata>>(
            () => own.GetMetadataAt(sequenceNumbers, cancellationToken),
            async fork =>
            {
                var numbers = sequenceNumbers.ToArray();
                var ofOrigin = numbers.Where(number => IsUpTo(number, fork)).ToArray();
                var ofOwn = numbers.Where(number => !IsUpTo(number, fork)).ToArray();
                var fromOrigin = ofOrigin.Length == 0 ? [] : await origin.GetMetadataAt(ofOrigin, cancellationToken);
                var fromOwn = ofOwn.Length == 0 ? [] : await own.GetMetadataAt(ofOwn, cancellationToken);
                return [.. fromOrigin, .. fromOwn];
            });

    /// <inheritdoc/>
    public Task<Option<AppendedEvent>> TryGetLastInstanceOfAny(EventSourceId eventSourceId, IEnumerable<EventTypeId> eventTypes) =>
        WithFork(
            () => own.TryGetLastInstanceOfAny(eventSourceId, eventTypes),
            async fork =>
            {
                var types = eventTypes.ToArray();
                var mine = await own.TryGetLastInstanceOfAny(eventSourceId, types);
                return mine.TryGetValue(out _) ? mine : (await LastInOrigin([eventSourceId], types, fork))[eventSourceId];
            });

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<EventSourceId, IReadOnlyList<AppendedEvent>>> GetInstancesOfAnyInRange(
        IEnumerable<EventSourceId> eventSourceIds,
        IEnumerable<EventTypeId> eventTypes,
        EventSequenceNumber from,
        EventSequenceNumber upTo,
        CancellationToken cancellationToken = default) =>
        WithFork(
            () => own.GetInstancesOfAnyInRange(eventSourceIds, eventTypes, from, upTo, cancellationToken),
            async fork =>
            {
                var sources = eventSourceIds.ToArray();
                var types = eventTypes.ToArray();
                var fromOrigin = IsUpTo(from, fork)
                    ? await origin.GetInstancesOfAnyInRange(sources, types, from, upTo.Value < fork.Value ? upTo : fork, cancellationToken)
                    : new Dictionary<EventSourceId, IReadOnlyList<AppendedEvent>>();
                var fromOwn = upTo.Value > fork.Value
                    ? await own.GetInstancesOfAnyInRange(sources, types, from.Value > fork.Value ? from : fork.Next(), upTo, cancellationToken)
                    : new Dictionary<EventSourceId, IReadOnlyList<AppendedEvent>>();

                var combined = new Dictionary<EventSourceId, IReadOnlyList<AppendedEvent>>();
                foreach (var source in fromOrigin.Keys.Concat(fromOwn.Keys).Distinct())
                {
                    combined[source] =
                    [
                        .. fromOrigin.TryGetValue(source, out var ofOrigin) ? ofOrigin : [],
                        .. fromOwn.TryGetValue(source, out var ofOwn) ? ofOwn : []
                    ];
                }

                return (IReadOnlyDictionary<EventSourceId, IReadOnlyList<AppendedEvent>>)combined;
            });

    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<EventSourceId, Option<AppendedEvent>>> GetLastInstancesOfAny(IEnumerable<EventSourceId> eventSourceIds, IEnumerable<EventTypeId> eventTypes) =>
        WithFork(
            () => own.GetLastInstancesOfAny(eventSourceIds, eventTypes),
            async fork =>
            {
                var sources = eventSourceIds.ToArray();
                var types = eventTypes.ToArray();
                var mine = await own.GetLastInstancesOfAny(sources, types);
                var missing = sources.Where(source => !mine.TryGetValue(source, out var found) || !found.TryGetValue(out _)).ToArray();
                if (missing.Length == 0)
                {
                    return mine;
                }

                var fromOrigin = await LastInOrigin(missing, types, fork);
                var combined = new Dictionary<EventSourceId, Option<AppendedEvent>>(mine);
                foreach (var source in missing)
                {
                    combined[source] = fromOrigin[source];
                }

                return combined;
            });

    /// <inheritdoc/>
    public Task<IEventCursor> GetFromSequenceNumber(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default)
    {
        var types = eventTypes?.ToArray();
        var tagged = tags?.ToArray();
        return Read(
            sequenceNumber,
            () => origin.GetFromSequenceNumber(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, types, tagged, cancellationToken),
            () => own.GetFromSequenceNumber(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, types, tagged, cancellationToken));
    }

    /// <inheritdoc/>
    public Task<IEventCursor> GetFromSequenceNumberWithHistory(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default)
    {
        var types = eventTypes?.ToArray();
        var tagged = tags?.ToArray();
        return Read(
            sequenceNumber,
            () => origin.GetFromSequenceNumberWithHistory(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, types, tagged, cancellationToken),
            () => own.GetFromSequenceNumberWithHistory(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, types, tagged, cancellationToken));
    }

    /// <inheritdoc/>
    public Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default)
    {
        var types = eventTypes?.ToArray();
        var tagged = tags?.ToArray();
        return Read(
            start,
            () => origin.GetRange(start, end, eventSourceId, types, tagged, cancellationToken),
            () => own.GetRange(start, end, eventSourceId, types, tagged, cancellationToken));
    }

    /// <inheritdoc/>
    public Task<IEventCursor> GetRangeWithHistory(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default)
    {
        var types = eventTypes?.ToArray();
        var tagged = tags?.ToArray();
        return Read(
            start,
            () => origin.GetRangeWithHistory(start, end, eventSourceId, types, tagged, cancellationToken),
            () => own.GetRangeWithHistory(start, end, eventSourceId, types, tagged, cancellationToken));
    }

    /// <inheritdoc/>
    public Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId, IEnumerable<EventType>? eventTypes, IEnumerable<Tag>? tags, EventSourceType? eventSourceType, EventStreamType? eventStreamType, CancellationToken cancellationToken)
    {
        var types = eventTypes?.ToArray();
        var tagged = tags?.ToArray();
        return Read(
            start,
            () => origin.GetRange(start, end, eventSourceId, types, tagged, eventSourceType, eventStreamType, cancellationToken),
            () => own.GetRange(start, end, eventSourceId, types, tagged, eventSourceType, eventStreamType, cancellationToken));
    }

    /// <inheritdoc/>
    public Task<IEventCursor> ReadBackAppend(EventSequenceNumber first, EventSequenceNumber last, CancellationToken cancellationToken = default) =>
        own.ReadBackAppend(first, last, cancellationToken);

    /// <inheritdoc/>
    public Task<IEventCursor> GetEventsWithLimit(
        EventSequenceNumber start,
        int limit,
        EventSourceId? eventSourceId = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? eventTypes = default,
        IEnumerable<Tag>? tags = default,
        CancellationToken cancellationToken = default) =>
        WithFork(
            () => own.GetEventsWithLimit(start, limit, eventSourceId, eventStreamType, eventStreamId, eventTypes, tags, cancellationToken),
            async fork =>
            {
                var types = eventTypes?.ToArray();
                var tagged = tags?.ToArray();
                var fromOrigin = IsUpTo(start, fork)
                    ? await ReadAll(await origin.GetEventsWithLimit(start, limit, eventSourceId, eventStreamType, eventStreamId, types, tagged, cancellationToken), fork, limit)
                    : [];
                if (fromOrigin.Count >= limit)
                {
                    return (IEventCursor)new MaterializedEventCursor(fromOrigin);
                }

                var fromOwn = await ReadAll(await own.GetEventsWithLimit(start, limit - fromOrigin.Count, eventSourceId, eventStreamType, eventStreamId, types, tagged, cancellationToken), null, limit - fromOrigin.Count);
                return new MaterializedEventCursor([.. fromOrigin, .. fromOwn]);
            });

    /// <inheritdoc/>
    public Task<IEventCursor> GetWindow(EventSequenceNumber from, EventSequenceNumber until, int limit, bool descending, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        WithFork(
            () => own.GetWindow(from, until, limit, descending, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, cancellationToken),
            async fork =>
            {
                var types = eventTypes?.ToArray();
                var tagged = tags?.ToArray();
                Task<IReadOnlyList<AppendedEvent>> FromOrigin(int take) => IsUpTo(from, fork)
                    ? ReadAllAsync(origin.GetWindow(from, until.Value < fork.Value ? until : fork, take, descending, eventSourceId, eventSourceType, eventStreamType, eventStreamId, types, tagged, cancellationToken), fork, take)
                    : Task.FromResult<IReadOnlyList<AppendedEvent>>([]);
                Task<IReadOnlyList<AppendedEvent>> FromOwn(int take) => until.Value > fork.Value
                    ? ReadAllAsync(own.GetWindow(from.Value > fork.Value ? from : fork.Next(), until, take, descending, eventSourceId, eventSourceType, eventStreamType, eventStreamId, types, tagged, cancellationToken), null, take)
                    : Task.FromResult<IReadOnlyList<AppendedEvent>>([]);

                var first = descending ? await FromOwn(limit) : await FromOrigin(limit);
                IReadOnlyList<AppendedEvent> second = [];
                if (first.Count < limit)
                {
                    second = descending ? await FromOrigin(limit - first.Count) : await FromOwn(limit - first.Count);
                }

                return (IEventCursor)new MaterializedEventCursor([.. first, .. second]);
            });

    /// <inheritdoc/>
    public Task<EventCount> GetCountMatching(EventSequenceQueryCriteria criteria) => own.GetCountMatching(criteria);

    /// <inheritdoc/>
    public Task<IEventCursor> GetPage(EventSequenceQueryCriteria criteria, int skip, int take, EventSequenceQuerySort? sort = null, CancellationToken cancellationToken = default) =>
        own.GetPage(criteria, skip, take, sort, cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<HistogramBucket>> GetHistogram(
        HistogramResolution resolution,
        EventSequenceQueryCriteria criteria,
        TimeSpan? maximumDuration = null,
        CancellationToken cancellationToken = default) =>
        own.GetHistogram(resolution, criteria, maximumDuration, cancellationToken);

    /// <inheritdoc/>
    public Task<EventSequenceNumber?> GetForkPoint() => ForkPoint();

    /// <summary>
    /// Get the fork point, asking for it once it is known; a failed attempt, or one that found none, is asked again next time.
    /// </summary>
    /// <returns>The fork point, or null when the branch is no longer open.</returns>
    /// <remarks>
    /// A rehearsal has no fork point until its first own event is appended, and a branch that is no longer open has none,
    /// so only a fork point that was found is kept.
    /// </remarks>
    protected async Task<EventSequenceNumber?> ForkPoint()
    {
        var current = _forkPoint;
        if (current?.IsFaulted != false || current.IsCanceled)
        {
            current = _forkPoint = forkPoint();
        }

        var found = await current;
        if (found is null || !rememberForkPoint)
        {
            _ = Interlocked.CompareExchange(ref _forkPoint, null, current);
        }

        return found;
    }

    static bool IsUpTo(EventSequenceNumber sequenceNumber, EventSequenceNumber fork) =>
        sequenceNumber.IsActualValue && fork.IsActualValue && sequenceNumber.Value <= fork.Value;

    static async Task<IReadOnlyList<AppendedEvent>> ReadAllAsync(Task<IEventCursor> cursor, EventSequenceNumber? upTo, int limit) =>
        await ReadAll(await cursor, upTo, limit);

    static async Task<IReadOnlyList<AppendedEvent>> ReadAll(IEventCursor cursor, EventSequenceNumber? upTo, int limit)
    {
        using (cursor)
        {
            var events = new List<AppendedEvent>();
            while (events.Count < limit && await cursor.MoveNext())
            {
                events.AddRange(cursor.Current.Where(@event => upTo is null || @event.Context.SequenceNumber.Value <= upTo.Value).Take(limit - events.Count));
            }

            return events;
        }
    }

    /// <summary>
    /// Run a read against the branch only when the branch is no longer open or forked from an empty origin, otherwise
    /// against the origin up to the fork point and the branch.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="ownOnly">The read of the branch's own events.</param>
    /// <param name="withFork">The read across the fork point.</param>
    /// <returns>The result.</returns>
    async Task<T> WithFork<T>(Func<Task<T>> ownOnly, Func<EventSequenceNumber, Task<T>> withFork)
    {
        var fork = await ForkPoint();
        return fork is { IsActualValue: true } actual ? await withFork(actual) : await ownOnly();
    }

    async Task<IEventCursor> Read(EventSequenceNumber from, Func<Task<IEventCursor>> fromOrigin, Func<Task<IEventCursor>> fromOwn)
    {
        var fork = await ForkPoint();
        if (fork is not { IsActualValue: true } actual || !IsUpTo(from, actual))
        {
            return await fromOwn();
        }

        return new ForkPointCursor(await fromOrigin(), actual, fromOwn);
    }

    async Task<EventSequenceNumber> OriginTail(
        EventSequenceNumber fork,
        EventType[]? eventTypes,
        EventSourceId? eventSourceId = null,
        EventSourceType? eventSourceType = null,
        EventStreamId? eventStreamId = null,
        EventStreamType? eventStreamType = null)
    {
        var tail = await origin.GetTailSequenceNumber(eventTypes, eventSourceId, eventSourceType, eventStreamId, eventStreamType);
        if (!tail.IsActualValue || tail.Value <= fork.Value)
        {
            return tail;
        }

        // The origin moved on after the fork for this scope; the last match up to the fork is the newest one before it.
        using var cursor = await origin.GetWindow(EventSequenceNumber.First, fork, 1, true, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes);
        return await cursor.MoveNext() && cursor.Current.FirstOrDefault() is { } last ? last.Context.SequenceNumber : EventSequenceNumber.Unavailable;
    }

    async Task<IReadOnlyDictionary<EventSourceId, Option<AppendedEvent>>> LastInOrigin(EventSourceId[] eventSourceIds, EventTypeId[] eventTypes, EventSequenceNumber fork)
    {
        var instances = await origin.GetInstancesOfAnyInRange(eventSourceIds, eventTypes, EventSequenceNumber.First, fork);
        return eventSourceIds.ToDictionary(
            source => source,
            source => instances.TryGetValue(source, out var found) && found.Count > 0
                ? (Option<AppendedEvent>)found.MaxBy(@event => @event.Context.SequenceNumber.Value)!
                : Option<AppendedEvent>.None());
    }
}
