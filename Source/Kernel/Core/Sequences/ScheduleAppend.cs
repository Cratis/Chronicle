// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Represents the command for scheduling an event to be appended when it is due.
/// </summary>
/// <param name="EventStore">The event store the sequence belongs to.</param>
/// <param name="Namespace">The namespace within the event store.</param>
/// <param name="EventSequenceId">The event sequence to append to.</param>
/// <param name="Key">The key of the schedule, unique in the event sequence. Scheduling a key that is pending replaces it.</param>
/// <param name="Due">When the event is appended.</param>
/// <param name="EventSourceId">The event source the event belongs to.</param>
/// <param name="EventSourceType">The type of event source.</param>
/// <param name="EventStreamType">The stream type within the event source.</param>
/// <param name="EventStreamId">The stream within the stream type.</param>
/// <param name="EventType">The type of event being appended.</param>
/// <param name="Content">The content of the event, as serialized JSON.</param>
/// <param name="NamedTags">Optional structured named tags.</param>
/// <param name="CorrelationId">Optional correlation identifier. Defaults to a new one when not provided.</param>
/// <param name="Tags">The tags to associate with the event.</param>
/// <param name="Occurred">Optional occurred time. If null, the event occurred when it was due.</param>
/// <param name="Subject">Optional subject that identifies the compliance target for the event.</param>
/// <param name="Causation">Optional caller-supplied causation chain. Defaults to the request causation when not provided.</param>
/// <param name="CausedBy">Optional identity for application callers. Chronicle users are always recorded as the current principal.</param>
/// <param name="EventSource">Optional registered event source definition the event is appended through.</param>
/// <remarks>
/// <para>
/// Nothing enters the event sequence until the event is due: a schedule is stored intent, not a future event. When it is due the
/// kernel appends the event with an idempotency key made of the key and the revision, so it is appended once however delivery repeats.
/// </para>
/// <para>
/// The event is stored until it is due, so an event type with personal or protected data is rejected: it would be held unprotected.
/// </para>
/// </remarks>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.EventSequences)]
public record ScheduleAppend(
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    Concepts.EventSequences.EventSequenceId EventSequenceId,
    string Key,
    DateTimeOffset Due,
    EventSourceId EventSourceId,
    EventSourceType EventSourceType,
    EventStreamType EventStreamType,
    EventStreamId EventStreamId,
    EventType EventType,
    string Content,
    IEnumerable<NamedTag>? NamedTags = default,
    Guid? CorrelationId = default,
    IEnumerable<string>? Tags = default,
    DateTimeOffset? Occurred = default,
    string? Subject = default,
    IEnumerable<Causation>? Causation = default,
    Identity? CausedBy = default,
    string? EventSource = default)
{
    /// <summary>
    /// Handles the command by storing the schedule.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> holding the schedules.</param>
    /// <param name="causation">The <see cref="RequestCausation"/> describing the request behind the schedule.</param>
    /// <param name="principalAccessor">The <see cref="ICurrentPrincipalAccessor"/> resolving who is scheduling.</param>
    /// <returns>The <see cref="ScheduleAppendResult"/> describing the outcome.</returns>
    public Task<ScheduleAppendResult> Handle(IGrainFactory grainFactory, RequestCausation causation, ICurrentPrincipalAccessor principalAccessor)
    {
        var route = AppendRoute.Resolve(EventSourceType?.Value, EventStreamType?.Value, EventStreamId?.Value);
        var @event = new EventSequences.EventToAppend(
            route.SourceType,
            EventSourceId,
            route.StreamType,
            route.StreamId,
            EventType.ToChronicle(),
            (Tags ?? []).Select(tag => (Tag)tag),
            JsonNode.Parse(Content)!.AsObject(),
            Occurred,
            string.IsNullOrWhiteSpace(Subject) ? null : new Subject(Subject))
        {
            NamedTags = NamedTags.ToChronicleNamedTags(),
            EventSource = string.IsNullOrEmpty(EventSource) ? null : new EventSourceName(EventSource)
        };

        return ScheduledAppendsKey.Resolve(grainFactory, EventStore, Namespace).Schedule(
            EventSequenceId.Value,
            Key,
            Due,
            @event,
            Causation?.ToChronicle() ?? causation.GetCurrentChain(),
            principalAccessor.Current.ResolveCausedBy(CausedBy),
            CorrelationId ?? Guid.NewGuid());
    }
}
