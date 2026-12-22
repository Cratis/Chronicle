// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences;

/// <content>
/// Copying production's event log into the event log of a live rehearsal, and telling rehearsals production moved on.
/// </content>
/// <remarks>
/// <para>
/// The event log of a rehearsal copies production's events before it numbers an event of its own, and whenever production
/// tells it that it appended (see <see cref="RehearsalMirroring"/>). This grain is the only writer of the rehearsal's event
/// log, so every event gets its position from one place and positions never move: an observer of the rehearsal reads
/// production's events and the rehearsal's own in one order, live, on catch-up and on recovery alike.
/// </para>
/// <para>
/// The copies claim nothing in the rehearsal's constraint indexes: the rehearsal checks production's indexes as well, and
/// production's events claim there.
/// </para>
/// <para>
/// Production's event log tells the event logs of its open rehearsals that it appended, at most once per
/// <see cref="RehearsalNotificationDelay"/>, without waiting for them. A rehearsal that misses a notification copies the
/// events before its next event of its own, or at the next notification.
/// </para>
/// </remarks>
public partial class EventSequence
{
    /// <summary>
    /// The most events of production copied in one write.
    /// </summary>
    internal const int MirrorBatchSize = 500;

    /// <summary>
    /// How long production's event log gathers appends before it tells its rehearsals.
    /// </summary>
    internal static readonly TimeSpan RehearsalNotificationDelay = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// How long the list of open rehearsals production tells is reused before it is read again.
    /// </summary>
    internal static readonly TimeSpan OpenRehearsalsReuse = TimeSpan.FromSeconds(10);

    BranchScope? _rehearsalOfThisLog;
    bool _rehearsalOfThisLogResolved;
    bool _mirrorPositionRead;
    DateTimeOffset? _mirroredIncarnation;
    EventSequenceNumber? _mirroredThrough;
    IGrainTimer? _rehearsalNotificationTimer;
    IReadOnlyList<BranchScope> _openRehearsals = [];
    DateTimeOffset _openRehearsalsRead = DateTimeOffset.MinValue;

    /// <summary>
    /// Gets whether this is the event log of a rehearsal, which copies production's event log.
    /// </summary>
    bool MirrorsOrigin => RehearsalOfThisLog is not null;

    /// <summary>
    /// Gets whether this is production's event log, which tells its rehearsals when it appended.
    /// </summary>
    bool NotifiesRehearsals =>
        _eventSequenceId.IsEventLog &&
        !BranchScope.IsScoped(_eventSequenceKey.Namespace) &&
        _eventSequenceKey.EventStore != Concepts.EventStoreName.System;

    BranchScope? RehearsalOfThisLog
    {
        get
        {
            if (!_rehearsalOfThisLogResolved)
            {
                _rehearsalOfThisLog = _eventSequenceId.IsEventLog && BranchScope.FromNamespace(_eventSequenceKey.Namespace) is { IsRehearsal: true } scope ? scope : null;
                _rehearsalOfThisLogResolved = true;
            }

            return _rehearsalOfThisLog;
        }
    }

    IEventSequenceStorage OriginEventLog => storage
        .GetEventStore(_eventSequenceKey.EventStore)
        .GetNamespace(RehearsalOfThisLog!.OriginNamespace)
        .GetEventSequence(EventSequenceId.Log);

    /// <inheritdoc/>
    public async Task MirrorOrigin()
    {
        if (!MirrorsOrigin || HasLiveMergeFence())
        {
            return;
        }

        // A merged rehearsal is deleted, and comes back empty on its next use: nothing is copied into it in between.
        var scope = RehearsalOfThisLog!;
        var open = (await storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(scope.Namespace).Branches.GetOpen() ?? []).FirstOrDefault(scope.Describes);
        if (open is null)
        {
            _mirrorPositionRead = false;
            return;
        }

        if (await MirroredThrough(open.Started) is { } mirroredThrough)
        {
            await MirrorFrom(mirroredThrough);
        }
    }

    /// <summary>
    /// Copy what production has now, before events of the rehearsal are numbered.
    /// </summary>
    /// <returns>The tail of production copied, which is the watermark of the events appended next.</returns>
    async Task<EventSequenceNumber> MirrorOriginForAppend()
    {
        if (await MirroredThrough(_branch!.Started) is { } mirroredThrough)
        {
            return HasLiveMergeFence() ? mirroredThrough : await MirrorFrom(mirroredThrough);
        }

        // The rehearsal's first event: copying starts here, since nothing before it can change a copy of the rehearsal.
        // It is numbered right after production's tail, so the rehearsal's event log reads production's event log up to
        // it and its own events after it as one sequence, which a replay rebuilds the rehearsal's read models from.
        var tail = await OriginEventLog.GetTailSequenceNumber();
        _mirroredThrough = tail.IsActualValue ? tail : EventSequenceNumber.BeforeFirst;
        State.SequenceNumber = tail.IsActualValue ? tail.Next() : EventSequenceNumber.First;
        return _mirroredThrough;
    }

    /// <summary>
    /// Get how far production has been copied, reading it from the rehearsal's event log when not known.
    /// </summary>
    /// <param name="incarnation">When the rehearsal, as it is registered now, was started: a merged rehearsal starts over.</param>
    /// <returns>How far production has been copied, or null when copying has not started.</returns>
    async Task<EventSequenceNumber?> MirroredThrough(DateTimeOffset incarnation)
    {
        if (_mirroredIncarnation != incarnation)
        {
            _mirroredIncarnation = incarnation;
            _mirrorPositionRead = false;
        }

        if (_mirrorPositionRead)
        {
            return _mirroredThrough;
        }

        var tail = await EventSequenceStorage.GetTailSequenceNumber();
        _mirroredThrough = tail.IsActualValue ? RehearsalMirroring.MirroredThrough(await EventSequenceStorage.GetEventAt(tail)) : null;
        _mirrorPositionRead = true;
        return _mirroredThrough;
    }

    async Task<EventSequenceNumber> MirrorFrom(EventSequenceNumber mirroredThrough)
    {
        var origin = OriginEventLog;
        var tail = await origin.GetTailSequenceNumber();
        var first = RehearsalMirroring.FirstToMirror(mirroredThrough);
        if (!tail.IsActualValue || first.Value > tail.Value)
        {
            return mirroredThrough;
        }

        var batch = new List<EventToAppendToStorage>();
        var next = State.SequenceNumber;
        using (var cursor = await origin.GetRange(first, tail))
        {
            while (await cursor.MoveNext())
            {
                foreach (var @event in cursor.Current.Where(_ => _.Context.SequenceNumber.Value <= tail.Value && RehearsalMirroring.ShouldMirror(_, RehearsalOfThisLog!)))
                {
                    batch.Add(await CopyOfOriginEvent(@event, next));
                    next = next.Next();
                    if (batch.Count >= MirrorBatchSize)
                    {
                        await AppendMirrored(batch);
                        batch = [];
                    }
                }
            }
        }

        if (batch.Count > 0)
        {
            await AppendMirrored(batch);
        }

        _mirroredThrough = tail;
        return tail;
    }

    async Task<EventToAppendToStorage> CopyOfOriginEvent(AppendedEvent @event, EventSequenceNumber sequenceNumber)
    {
        var generations = new Dictionary<EventTypeGeneration, ExpandoObject>
        {
            [@event.Context.EventType.Generation] = @event.Content
        };

        foreach (var (generation, json) in @event.GenerationalContent)
        {
            var eventTypeGeneration = new EventTypeGeneration((uint)generation);
            if (generations.ContainsKey(eventTypeGeneration) || JsonNode.Parse(json) is not JsonObject content)
            {
                continue;
            }

            var schema = await EventTypesStorage.FindStoredSchemaFor(new(@event.Context.EventType.Id, eventTypeGeneration));
            generations[eventTypeGeneration] = expandoObjectConverter.ToExpandoObject(content, schema ?? new JsonSchema());
        }

        var causedBy = await IdentityStorage.GetFor(@event.Context.CausedBy);
        return RehearsalMirroring.ToAppend(@event, sequenceNumber, causedBy, generations, _timeProvider.GetUtcNow());
    }

    async Task AppendMirrored(List<EventToAppendToStorage> events)
    {
        var result = await AppendBatchWithNamespaceFence(
            events,
            () => events.Exists(@event => @event.NamedTags.Count > 0)
                ? EventSequenceStorage.AppendManyWithNamedTags(events)
                : EventSequenceStorage.AppendMany(events));
        if (result.TryGetError(out var duplicate))
        {
            throw new RehearsalMirrorCollided(_eventSequenceKey.Namespace, duplicate.NextAvailableSequenceNumber);
        }

        // The copies claim nothing in this rehearsal's constraint indexes, so an index that was current stays current.
        if (_constraintIndexPosition == events[0].SequenceNumber)
        {
            _constraintIndexPosition = events[^1].SequenceNumber.Next();
        }

        State.SequenceNumber = events[^1].SequenceNumber.Next();
        await CompleteConfirmedAppend(result.GetResult().ToList(), []);
    }

    /// <summary>
    /// Tell production's open rehearsals that production appended, once the appends of the next moments are gathered.
    /// </summary>
    async Task NotifyRehearsalsOfAppends()
    {
        if (!NotifiesRehearsals || _rehearsalNotificationTimer is not null)
        {
            return;
        }

        try
        {
            if ((await OpenRehearsals()).Count == 0)
            {
                return;
            }
        }
        catch (Exception ex)
        {
            logger.FailedNotifyingRehearsals(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, ex);
            return;
        }

        _rehearsalNotificationTimer = this.RegisterGrainTimer(
            NotifyRehearsals,
            new GrainTimerCreationOptions
            {
                DueTime = RehearsalNotificationDelay,
                Period = Timeout.InfiniteTimeSpan,
                Interleave = false
            });
    }

    async Task NotifyRehearsals()
    {
        _rehearsalNotificationTimer?.Dispose();
        _rehearsalNotificationTimer = null;
        try
        {
            foreach (var rehearsal in await OpenRehearsals())
            {
                await GrainFactory.GetEventSequence(EventSequenceId.Log, _eventSequenceKey.EventStore, rehearsal.ScopedNamespace).MirrorOrigin();
            }
        }
        catch (Exception ex)
        {
            // A rehearsal copies what it missed before its next event, or at the next notification.
            logger.FailedNotifyingRehearsals(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, ex);
        }
    }

    async Task<IReadOnlyList<BranchScope>> OpenRehearsals()
    {
        var now = _timeProvider.GetUtcNow();
        if (now - _openRehearsalsRead >= OpenRehearsalsReuse)
        {
            var open = await storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace).Branches.GetOpen() ?? [];
            _openRehearsals = [.. open.Where(_ => _.IsRehearsal).Select(_ => BranchScope.For(_eventSequenceKey.Namespace, _))];
            _openRehearsalsRead = now;
        }

        return _openRehearsals;
    }
}
