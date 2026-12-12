// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Microsoft.Extensions.Logging;
using IObserver = Cratis.Chronicle.Observation.IObserver;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    /// <inheritdoc/>
    public async Task MirrorOriginChanges(EventSourceId eventSourceId, IEnumerable<EventType> eventTypes)
    {
        if (!MirrorsOrigin)
        {
            return;
        }

        var affected = eventTypes.ToArray();
        await ApplyProductionChangesToCopies(eventSourceId);
        await ReplayReadModelsIn(_eventSequenceKey.Namespace, affected);
        foreach (var branch in await OpenBranchesOf(_eventSequenceKey.Namespace))
        {
            await ReplayReadModelsIn(branch.ScopedNamespace, affected);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Could not find the rehearsals and branches a changed event reaches")]
    static partial void FailedFindingRehearsalsAndBranchesForChange(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not replay the read models of {Scoped} after an event they see was changed")]
    static partial void FailedReplayingAfterChange(ILogger logger, Exception exception, EventStoreNamespaceName scoped);

    static RedactionReason ReasonOf(AppendedEvent redacted) =>
        redacted.Content.FirstOrDefault(_ => string.Equals(_.Key, "reason", StringComparison.OrdinalIgnoreCase)).Value is { } reason
            ? new RedactionReason(reason.ToString()!)
            : RedactionReason.Unknown;

    /// <summary>
    /// Make a redaction or revision production made of an event reach the rehearsals and branches that see it.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> of the changed events.</param>
    /// <param name="eventTypes">The types the events had before they were changed.</param>
    /// <param name="sequenceNumber">The sequence number of the changed event, or null when several were changed.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// <para>
    /// A rehearsal reads production's events from before its first own event from production's event log, and holds a copy
    /// of each later one: the copies are changed the way production's event was, by the rehearsal's own event log so that
    /// copying and changing never interleave. A branch reads its origin's event log up to its fork point.
    /// </para>
    /// <para>
    /// Each of them then replays its projections and reducers observing the events, which rebuild their read models from
    /// the whole event log; the copies they kept of production's instances are rebuilt with them. A branch of a rehearsal
    /// is replayed by the rehearsal, once its copies changed. Reactors are not replayed: they never see production's events.
    /// </para>
    /// </remarks>
    async Task ReachRehearsalsAndBranches(EventSourceId eventSourceId, IEnumerable<EventType> eventTypes, EventSequenceNumber? sequenceNumber = null)
    {
        if (!NotifiesRehearsals)
        {
            return;
        }

        var affected = eventTypes.ToArray();
        IEnumerable<BranchDescriptor> open;
        try
        {
            open = await storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace).Branches.GetOpen() ?? [];
        }
        catch (Exception exception)
        {
            FailedFindingRehearsalsAndBranchesForChange(logger, exception);
            return;
        }

        foreach (var branch in open)
        {
            var scope = BranchScope.For(_eventSequenceKey.Namespace, branch);
            if (scope.IsRehearsal)
            {
                await GrainFactory.GetEventSequence(EventSequenceId.Log, _eventSequenceKey.EventStore, scope.ScopedNamespace).MirrorOriginChanges(eventSourceId, affected);
            }
            else if (scope.OriginScope is null && (sequenceNumber is null || !branch.ForkPoint.IsActualValue || sequenceNumber.Value <= branch.ForkPoint.Value))
            {
                await ReplayReadModelsIn(scope.ScopedNamespace, affected);
            }
        }
    }

    /// <summary>
    /// Refuse changing an event a rehearsal or branch reads from its origin's event log.
    /// </summary>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="EventIsHeldByOrigin">The event is its origin's.</exception>
    async Task EnsureNotHeldByOrigin(EventSequenceNumber sequenceNumber)
    {
        if (await OwnEventsFrom() is { } first && sequenceNumber.IsActualValue && sequenceNumber.Value < first.Value)
        {
            throw new EventIsHeldByOrigin(_eventSequenceKey.Namespace, sequenceNumber);
        }
    }

    /// <summary>
    /// Get where the own events of a rehearsal's or branch's event log start, after what it reads from its origin.
    /// </summary>
    /// <returns>The first own position, or null when the event log reads nothing from an origin.</returns>
    async Task<EventSequenceNumber?> OwnEventsFrom() =>
        EventSequenceStorage is IBranchEventSequenceStorage composed && await composed.GetForkPoint() is { IsActualValue: true } forkPoint
            ? forkPoint.Next()
            : null;

    /// <summary>
    /// Keep the provenance a rehearsal or branch records on an event when it is redacted or revised, so a copy of
    /// production's event stays a copy and an event of its own keeps its watermark.
    /// </summary>
    /// <param name="causation">The causation of the change.</param>
    /// <param name="original">The event being changed.</param>
    /// <returns>The causation to store.</returns>
    IEnumerable<Causation> WithRetainedProvenance(IEnumerable<Causation> causation, AppendedEvent original) =>
        _branchScope is null && !BranchScope.IsScoped(_eventSequenceKey.Namespace)
            ? causation
            : [.. causation.Where(_ => !BranchProvenance.IsRetained(_.Type)), .. original.Context.Causation.Where(_ => BranchProvenance.IsRetained(_.Type))];

    /// <summary>
    /// Redact every event of an event source in the event log of a rehearsal or branch, one at a time, keeping each one's provenance.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/>.</param>
    /// <param name="reason">The <see cref="RedactionReason"/>.</param>
    /// <param name="eventTypes">The types to redact, or none for all.</param>
    /// <param name="correlationId">The <see cref="Cratis.Execution.CorrelationId"/> of the redaction.</param>
    /// <param name="causation">The causation of the redaction.</param>
    /// <param name="causedBy">The identities behind the redaction.</param>
    /// <returns>The types of the events redacted.</returns>
    /// <remarks>
    /// Only the rehearsal's or branch's own events are redacted, including a rehearsal's copies of production's later
    /// events; what it reads from its origin's event log is its origin's.
    /// </remarks>
    async Task<IEnumerable<EventType>> RedactInScope(
        EventSourceId eventSourceId,
        RedactionReason reason,
        IEnumerable<EventType> eventTypes,
        Cratis.Execution.CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<Concepts.Identities.IdentityId> causedBy)
    {
        var types = eventTypes.ToArray();
        var targets = new List<AppendedEvent>();
        using (var cursor = await EventSequenceStorage.GetFromSequenceNumber(await OwnEventsFrom() ?? EventSequenceNumber.First, eventSourceId, eventTypes: types.Length == 0 ? null : types))
        {
            while (await cursor.MoveNext())
            {
                targets.AddRange(cursor.Current.Where(_ => _.Context.EventType.Id != GlobalEventTypes.Redaction));
            }
        }

        var now = _timeProvider.GetUtcNow();
        foreach (var target in targets)
        {
            await Mutating(() => EventSequenceStorage.Redact(target.Context.SequenceNumber, reason, correlationId, CausationForStorage(WithRetainedProvenance(causation, target)), causedBy, now));
        }

        return targets.Select(_ => _.Context.EventType).Distinct().ToArray();
    }

    /// <summary>
    /// Change the copies of production's events of an event source the way production changed them.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/>.</param>
    /// <returns>Awaitable task.</returns>
    async Task ApplyProductionChangesToCopies(EventSourceId eventSourceId)
    {
        var copies = new List<AppendedEvent>();
        using (var cursor = await EventSequenceStorage.GetFromSequenceNumber(await OwnEventsFrom() ?? EventSequenceNumber.First, eventSourceId))
        {
            while (await cursor.MoveNext())
            {
                copies.AddRange(cursor.Current.Where(_ => BranchProvenance.MirroredFrom(_.Context.Causation) is { } origin && origin != _.Context.SequenceNumber));
            }
        }

        foreach (var copy in copies)
        {
            var origin = BranchProvenance.MirroredFrom(copy.Context.Causation)!;
            var current = await OriginEventLog.GetEventAt(origin);
            var causedBy = await IdentityStorage.GetFor(current.Context.CausedBy);
            var causation = WithRetainedProvenance(current.Context.Causation, copy);
            if (current.Context.EventType.Id == GlobalEventTypes.Redaction)
            {
                if (copy.Context.EventType.Id != GlobalEventTypes.Redaction)
                {
                    await Mutating(() => EventSequenceStorage.Redact(copy.Context.SequenceNumber, ReasonOf(current), current.Context.CorrelationId, CausationForStorage(causation), causedBy, current.Context.Occurred));
                }
            }
            else if (current.Context.EventType.Id == copy.Context.EventType.Id &&
                (current.Context.Hash != copy.Context.Hash || current.Context.Hash == EventHash.NotSet))
            {
                await Mutating(() => EventSequenceStorage.Revise(copy.Context.SequenceNumber, current.Context.EventType, current.Context.CorrelationId, CausationForStorage(causation), causedBy, current.Context.Occurred, current.Content, current.Context.Hash));
            }
        }
    }

    async Task<IEnumerable<BranchScope>> OpenBranchesOf(EventStoreNamespaceName rehearsal)
    {
        var @namespace = BranchScope.FromNamespace(rehearsal)!.Namespace;
        return ((await storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(@namespace).Branches.GetOpen()) ?? [])
            .Select(branch => BranchScope.For(@namespace, branch))
            .Where(scope => scope.OriginScope?.ScopedNamespace == rehearsal)
            .ToArray();
    }

    /// <summary>
    /// Replay the projections and reducers of a rehearsal or branch observing some event types, without waiting for them.
    /// </summary>
    /// <param name="scoped">The <see cref="EventStoreNamespaceName"/> of the rehearsal or branch.</param>
    /// <param name="eventTypes">The event types.</param>
    /// <returns>Awaitable task.</returns>
    async Task ReplayReadModelsIn(EventStoreNamespaceName scoped, IEnumerable<EventType> eventTypes)
    {
        var observers = (await ObserverStorage.GetReplayableObserversForEventTypes(eventTypes))
            .Where(observer => observer.Type is ObserverType.Projection or ObserverType.Reducer && observer.EventSequenceId.IsEventLog)
            .DistinctBy(observer => observer.Identifier)
            .ToArray();
        foreach (var observer in observers)
        {
            _ = AskForReplay(GrainFactory.GetGrain<IObserver>(new ObserverKey(observer.Identifier, _eventSequenceKey.EventStore, scoped, EventSequenceId.Log)), scoped);
        }
    }

    async Task AskForReplay(IObserver observer, EventStoreNamespaceName scoped)
    {
        try
        {
            await observer.Replay();
        }
        catch (Exception exception)
        {
            FailedReplayingAfterChange(logger, exception, scoped);
        }
    }
}
