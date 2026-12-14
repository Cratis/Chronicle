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
/// Represents the command for appending several events for one event source in a single transaction.
/// </summary>
/// <param name="EventStore">The event store the sequence belongs to.</param>
/// <param name="Namespace">The namespace within the event store.</param>
/// <param name="EventSequenceId">The event sequence to append to.</param>
/// <param name="EventSourceId">The event source every event belongs to.</param>
/// <param name="Events">The events to append.</param>
/// <param name="CorrelationId">Optional correlation identifier. Defaults to a new one when not provided.</param>
/// <param name="Tags">The tags to associate with every event in the batch.</param>
/// <param name="Occurred">Optional occurred time applied to every event in the batch. If null, the server sets each to approximately the time of append.</param>
/// <param name="Causation">Optional caller-supplied causation chain. Defaults to the request causation when not provided.</param>
/// <param name="CausedBy">Optional identity for application callers. Chronicle users are always recorded as the current principal.</param>
/// <param name="ConcurrencyScope">Optional concurrency scope to validate the append against. Defaults to no check when not provided.</param>
/// <param name="EffectReceipt">Optional occurrence effect to commit atomically with this batch.</param>
/// <param name="ExpectedIncarnation">Optional captured namespace identity, enforced whenever supplied.</param>
/// <param name="Schedules">Optional appends to schedule, committed with the events or not at all.</param>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.EventSequences)]
public record AppendMany(
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    Concepts.EventSequences.EventSequenceId EventSequenceId,
    EventSourceId EventSourceId,
    IEnumerable<EventToAppend> Events,
    Guid? CorrelationId = default,
    IEnumerable<string>? Tags = default,
    DateTimeOffset? Occurred = default,
    IEnumerable<Causation>? Causation = default,
    Identity? CausedBy = default,
    ConcurrencyScope? ConcurrencyScope = default,
    Occurrences.EffectReceipt? EffectReceipt = default,
    NamespaceIncarnationId? ExpectedIncarnation = default,
    IEnumerable<ScheduledEventToAppend>? Schedules = default)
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
        var tags = (Tags ?? []).Select(tag => (Tag)tag).ToArray();
        var route = AppendRoute.Resolve(null, null, null);
        var events = Events.Select((@event, index) => new EventSequences.EventToAppend(
            route.SourceType,
            EventSourceId,
            route.StreamType,
            route.StreamId,
            @event.EventType.ToChronicle(),
            tags,
            JsonNode.Parse(@event.Content)!.AsObject(),
            Occurred,
            Subject: string.IsNullOrWhiteSpace(@event.Subject) ? null : new Subject(@event.Subject))
        {
            NamedTags = namedTagsPerEvent is null ? [] : namedTagsPerEvent[index]
        });

        var concurrencyScopes = new Concepts.EventSequences.Concurrency.ConcurrencyScopes(
            new Dictionary<EventSourceId, Concepts.EventSequences.Concurrency.ConcurrencyScope>
            {
                [EventSourceId] = ConcurrencyScope?.ToChronicle() ?? Concepts.EventSequences.Concurrency.ConcurrencyScope.None
            });

        var correlationId = CorrelationId ?? Guid.NewGuid();
        var causationChain = ResolveCausation(causation);
        var identity = principalAccessor.Current.ResolveCausedBy(CausedBy);

        if (Schedules?.Any() == true)
        {
            return AppendWithSchedules(eventSequence, events, correlationId, causationChain, identity, concurrencyScopes, tags, route);
        }

        if (ExpectedIncarnation is not null)
        {
            return NamespaceActivation.OnCurrentActivation(() => EffectReceipt is null
                ? eventSequence.AppendManyToNamespace(ExpectedIncarnation, events, correlationId, causationChain, identity, concurrencyScopes)
                : eventSequence.AppendManyWithEffectReceiptToNamespace(ExpectedIncarnation, events, correlationId, causationChain, identity, concurrencyScopes, EffectReceipt)).WithUnknownOutcome(correlationId);
        }

        return (EffectReceipt is null
            ? eventSequence.AppendMany(events, correlationId, causationChain, identity, concurrencyScopes)
            : eventSequence.AppendManyWithEffectReceipt(events, correlationId, causationChain, identity, concurrencyScopes, EffectReceipt)).WithUnknownOutcome(correlationId);
    }

    /// <summary>Appends the events and commits the schedules with them, or neither.</summary>
    /// <param name="eventSequence">The event sequence.</param>
    /// <param name="events">The events to append.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causationChain">The causation chain.</param>
    /// <param name="identity">The identity the events are appended as.</param>
    /// <param name="concurrencyScopes">The concurrency scopes of the events.</param>
    /// <param name="tags">The tags of the scheduled events.</param>
    /// <param name="route">The routing of the scheduled events.</param>
    /// <returns>The append result, with the outcome of each schedule.</returns>
    Task<AppendManyResult> AppendWithSchedules(
        EventSequences.IEventSequence eventSequence,
        IEnumerable<EventSequences.EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Concepts.Auditing.Causation> causationChain,
        Concepts.Identities.Identity identity,
        Concepts.EventSequences.Concurrency.ConcurrencyScopes concurrencyScopes,
        Tag[] tags,
        AppendRoute route)
    {
        // Schedules commit in the events' own transaction; a namespace fence or an effect receipt is a different one.
        if (ExpectedIncarnation is not null || EffectReceipt is not null)
        {
            return Task.FromResult(AppendManyResult.Failed(correlationId, [AppendError.SchedulesNotSupported]));
        }

        var schedules = Schedules!.Select(schedule => new ScheduledAppends.ScheduledAppendRequest(
            schedule.Key,
            schedule.Due,
            new EventSequences.EventToAppend(
                route.SourceType,
                schedule.EventSourceId,
                route.StreamType,
                route.StreamId,
                schedule.Event.EventType.ToChronicle(),
                tags,
                JsonNode.Parse(schedule.Event.Content)!.AsObject(),
                Occurred,
                Subject: string.IsNullOrWhiteSpace(schedule.Event.Subject) ? null : new Subject(schedule.Event.Subject))));

        return eventSequence.AppendManyWithSchedules(events, correlationId, causationChain, identity, concurrencyScopes, schedules).WithUnknownOutcome(correlationId);
    }

    /// <summary>Uses explicit causation when supplied, otherwise the request chain.</summary>
    /// <param name="causation">The request causation.</param>
    /// <returns>The causation chain for the batch.</returns>
    IEnumerable<Concepts.Auditing.Causation> ResolveCausation(RequestCausation causation) => Causation?.ToChronicle() ?? causation.GetCurrentChain();
}
