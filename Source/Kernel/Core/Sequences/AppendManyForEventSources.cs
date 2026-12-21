// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Represents the command for appending several events for several event sources in a single transaction.
/// </summary>
/// <param name="EventStore">The event store the sequence belongs to.</param>
/// <param name="Namespace">The namespace within the event store.</param>
/// <param name="EventSequenceId">The event sequence to append to.</param>
/// <param name="Events">The events to append, each carrying its own event source.</param>
/// <param name="CorrelationId">Optional correlation identifier. Defaults to a new one when not provided.</param>
/// <param name="Tags">The tags to associate with every event in the batch, in addition to each event's own tags.</param>
/// <param name="Causation">Optional caller-supplied causation chain. Defaults to the request causation when not provided.</param>
/// <param name="CausedBy">Optional identity for application callers. Chronicle users are always recorded as the current principal.</param>
/// <param name="ConcurrencyScopes">Optional concurrency scopes to validate the append against, one per event source. An event source with no entry gets no check.</param>
/// <param name="EffectReceipt">Optional occurrence effect to commit atomically with this batch.</param>
/// <param name="ExpectedIncarnation">Optional captured namespace identity, enforced whenever supplied.</param>
/// <param name="Schedules">Optional appends to schedule, committed with the events or not at all.</param>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.EventSequences)]
public record AppendManyForEventSources(
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    Concepts.EventSequences.EventSequenceId EventSequenceId,
    IEnumerable<EventForEventSourceId> Events,
    Guid? CorrelationId = default,
    IEnumerable<string>? Tags = default,
    IEnumerable<Causation>? Causation = default,
    Identity? CausedBy = default,
    IEnumerable<EventSourceConcurrencyScope>? ConcurrencyScopes = default,
    Occurrences.EffectReceipt? EffectReceipt = default,
    NamespaceIncarnationId? ExpectedIncarnation = default,
    IEnumerable<ScheduledEvent>? Schedules = default)
{
    /// <summary>
    /// Handles the command by appending every event in one transaction.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to append through.</param>
    /// <param name="causation">The <see cref="RequestCausation"/> describing the request behind the append.</param>
    /// <param name="principalAccessor">The <see cref="ICurrentPrincipalAccessor"/> resolving who is appending.</param>
    /// <returns>The <see cref="AppendManyResult"/> describing the outcome, successful or not.</returns>
    /// <remarks>
    /// A rejected append (constraint or concurrency violation) is a normal, expected outcome of appending - not an
    /// exceptional condition - so it is reported on the returned <see cref="AppendManyResult"/> rather than thrown.
    /// </remarks>
    public Task<AppendManyResult> Handle(
        IGrainFactory grainFactory,
        RequestCausation causation,
        ICurrentPrincipalAccessor principalAccessor) => HandleWithNamedTags(grainFactory, causation, principalAccessor, null);

    /// <summary>
    /// Handles the batch with per-event named tags.
    /// </summary>
    /// <param name="grainFactory">The grain factory.</param>
    /// <param name="causation">The request causation.</param>
    /// <param name="principalAccessor">The current principal.</param>
    /// <param name="namedTagsPerEvent">Named tags, one collection per event.</param>
    /// <returns>The append result.</returns>
    internal Task<AppendManyResult> HandleWithNamedTags(
        IGrainFactory grainFactory,
        RequestCausation causation,
        ICurrentPrincipalAccessor principalAccessor,
        IReadOnlyList<IReadOnlyCollection<Concepts.Events.NamedTag>>? namedTagsPerEvent)
    {
        var eventSequence = grainFactory.GetEventSequence(EventSequenceId, EventStore, Namespace);
        var globalTags = (Tags ?? []).Select(tag => (Tag)tag).ToArray();
        var eventsList = Events.ToList();
        var events = CreateEvents(eventsList, globalTags, namedTagsPerEvent);

        var correlationId = CorrelationId ?? Guid.NewGuid();
        var causationChain = ResolveCausation(causation);
        var identity = principalAccessor.Current.ResolveCausedBy(CausedBy);
        var scopes = (ConcurrencyScopes ?? []).ToChronicle();
        if (scopes.TryGetError(out var error))
        {
            return Task.FromResult(new AppendManyResult
            {
                CorrelationId = correlationId,
                Errors = [error]
            });
        }

        var conjunctions = scopes.GetResult();
        if (Schedules?.Any() == true)
        {
            return AppendWithSchedules(eventSequence, events, correlationId, causationChain, identity, conjunctions, globalTags);
        }

        if (ExpectedIncarnation is not null)
        {
            return NamespaceActivation.OnCurrentActivation(() => EffectReceipt is null
                ? eventSequence.AppendManyWithConjunctionsToNamespace(ExpectedIncarnation, events, correlationId, causationChain, identity, conjunctions)
                : eventSequence.AppendManyWithConjunctionsAndEffectReceiptToNamespace(ExpectedIncarnation, events, correlationId, causationChain, identity, conjunctions, EffectReceipt)).WithUnknownOutcome(correlationId);
        }

        if (conjunctions.HasRepeatedIds)
        {
            return (EffectReceipt is null
                ? eventSequence.AppendManyWithConjunctions(events, correlationId, causationChain, identity, conjunctions)
                : eventSequence.AppendManyWithConjunctionsAndEffectReceipt(events, correlationId, causationChain, identity, conjunctions, EffectReceipt)).WithUnknownOutcome(correlationId);
        }

        var legacyScopes = new Concepts.EventSequences.Concurrency.ConcurrencyScopes(conjunctions.Entries.ToDictionary(_ => _.EventSourceId, _ => _.Scope));
        var append = EffectReceipt is null
            ? eventSequence.AppendMany(events, correlationId, causationChain, identity, legacyScopes)
            : eventSequence.AppendManyWithEffectReceipt(events, correlationId, causationChain, identity, legacyScopes, EffectReceipt);
        return WithScopePositions(append.WithUnknownOutcome(correlationId), conjunctions);
    }

    /// <summary>Pairs each event with its optional named tags in input order.</summary>
    /// <param name="events">The caller's materialized events.</param>
    /// <param name="globalTags">The tags shared by the batch.</param>
    /// <param name="namedTagsPerEvent">Optional named tags aligned with the events.</param>
    /// <returns>The events ready for grain dispatch.</returns>
    static IEnumerable<EventSequences.EventToAppend> CreateEvents(
        IReadOnlyList<EventForEventSourceId> events,
        Tag[] globalTags,
        IReadOnlyList<IReadOnlyCollection<Concepts.Events.NamedTag>>? namedTagsPerEvent) =>
        events.Select((@event, index) => CreateEvent(@event, globalTags, namedTagsPerEvent?[index] ?? []));

    /// <summary>Converts one event while preserving its routing, tags, and audit metadata.</summary>
    /// <param name="event">The event supplied by the caller.</param>
    /// <param name="globalTags">The tags shared by the batch.</param>
    /// <param name="namedTags">The named tags for this event.</param>
    /// <returns>The event ready for grain dispatch.</returns>
    static EventSequences.EventToAppend CreateEvent(EventForEventSourceId @event, Tag[] globalTags, IReadOnlyCollection<Concepts.Events.NamedTag> namedTags)
    {
        var route = AppendRoute.Resolve(@event.EventSourceType, @event.EventStreamType, @event.EventStreamId);
        return new EventSequences.EventToAppend(
            route.SourceType,
            @event.EventSourceId,
            route.StreamType,
            route.StreamId,
            @event.EventType.ToChronicle(),
            (@event.Tags ?? []).Select(tag => (Tag)tag).Concat(globalTags).Distinct(),
            JsonNode.Parse(@event.Content)!.AsObject(),
            @event.Occurred,
            Subject: string.IsNullOrWhiteSpace(@event.Subject) ? null : new Subject(@event.Subject))
        {
            NamedTags = namedTags,
            Causation = @event.Causation?.ToChronicle(),
            EventSource = string.IsNullOrEmpty(@event.EventSource) ? null : new EventSourceName(@event.EventSource)
        };
    }

    static async Task<AppendManyResult> WithScopePositions(Task<AppendManyResult> append, Concepts.EventSequences.Concurrency.ConcurrencyScopeConjunctions scopes)
    {
        var result = await append;
        if (!result.HasConcurrencyViolations) return result;

        return new AppendManyResult
        {
            CorrelationId = result.CorrelationId,
            SequenceNumbers = result.SequenceNumbers,
            ConstraintViolations = result.ConstraintViolations,
            Errors = result.Errors,
            ConcurrencyCheckPerformed = result.ConcurrencyCheckPerformed,
            EffectReceipt = result.EffectReceipt,
            EffectAlreadyRecorded = result.EffectAlreadyRecorded,
            ConcurrencyViolations = result.ConcurrencyViolations.Select(violation =>
            {
                var entry = scopes.Entries.Single(_ => _.EventSourceId == violation.EventSourceId);
                return violation with { ScopeIndex = entry.ScopeIndex, Scope = entry.Scope.ToApi() };
            }).ToArray()
        };
    }

    /// <summary>Appends the events and commits the schedules with them, or neither.</summary>
    /// <param name="eventSequence">The event sequence.</param>
    /// <param name="events">The events to append.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causationChain">The causation chain.</param>
    /// <param name="identity">The identity the events are appended as.</param>
    /// <param name="conjunctions">The concurrency scopes of the events.</param>
    /// <param name="globalTags">The tags applied to every event.</param>
    /// <returns>The append result, with the outcome of each schedule.</returns>
    Task<AppendManyResult> AppendWithSchedules(
        EventSequences.IEventSequence eventSequence,
        IEnumerable<EventSequences.EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Concepts.Auditing.Causation> causationChain,
        Concepts.Identities.Identity identity,
        Concepts.EventSequences.Concurrency.ConcurrencyScopeConjunctions conjunctions,
        Tag[] globalTags)
    {
        // Schedules commit in the events' own transaction; a namespace fence, an effect receipt or a conjunction is a different one.
        if (ExpectedIncarnation is not null || EffectReceipt is not null || conjunctions.HasRepeatedIds)
        {
            return Task.FromResult(AppendManyResult.Failed(correlationId, [AppendError.SchedulesNotSupported]));
        }

        var schedules = Schedules!.Select(schedule => new ScheduledAppends.ScheduledAppendRequest(schedule.Key, schedule.Due, CreateEvent(schedule.Event.ToEventForEventSourceId(), globalTags, schedule.Event.NamedTags.ToChronicleNamedTags().ToArray())));
        var legacyScopes = new Concepts.EventSequences.Concurrency.ConcurrencyScopes(conjunctions.Entries.ToDictionary(_ => _.EventSourceId, _ => _.Scope));
        return WithScopePositions(eventSequence.AppendManyWithSchedules(events, correlationId, causationChain, identity, legacyScopes, schedules).WithUnknownOutcome(correlationId), conjunctions);
    }

    /// <summary>Uses explicit causation when supplied, otherwise the request chain.</summary>
    /// <param name="causation">The request causation.</param>
    /// <returns>The causation chain for the batch.</returns>
    IEnumerable<Concepts.Auditing.Causation> ResolveCausation(RequestCausation causation) => Causation?.ToChronicle() ?? causation.GetCurrentChain();
}
