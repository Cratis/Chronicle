// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Converts between <see cref="EventToAppend"/> and its contract representation.
/// </summary>
internal static class EventToAppendConverters
{
    /// <summary>
    /// Converts a contract <see cref="Contracts.Sequences.EventToAppend"/> to an <see cref="EventToAppend"/>.
    /// </summary>
    /// <param name="eventToAppend">The contract event to convert.</param>
    /// <returns>The converted event.</returns>
    public static EventToAppend ToApi(this Contracts.Sequences.EventToAppend eventToAppend) =>
        new(eventToAppend.EventType.ToApi(), eventToAppend.Content, eventToAppend.Subject);

    /// <summary>
    /// Converts a scheduled append from the generated contract.
    /// </summary>
    /// <param name="schedule">The contract schedule.</param>
    /// <returns>The converted schedule.</returns>
    public static ScheduledEvent ToApi(this Contracts.Sequences.ScheduledEvent schedule) =>
        new(schedule.Key, schedule.Due, schedule.Event.ToApi());

    /// <summary>
    /// Converts a named-tag batch event from the generated contract.
    /// </summary>
    /// <param name="eventToAppend">The contract event.</param>
    /// <returns>The converted event.</returns>
    public static EventToAppendWithNamedTags ToApi(this Contracts.Sequences.EventToAppendWithNamedTags eventToAppend) =>
        new(eventToAppend.EventType.ToApi(), eventToAppend.Content, eventToAppend.NamedTags.Select(tag => tag.ToApi()), eventToAppend.Subject);

    /// <summary>
    /// Converts a named-tag event source event from the generated contract.
    /// </summary>
    /// <param name="event">The contract event.</param>
    /// <returns>The converted event.</returns>
    public static EventForEventSourceIdWithNamedTags ToApi(this Contracts.Sequences.EventForEventSourceIdWithNamedTags @event) =>
        new(
            @event.EventSourceId,
            @event.EventSourceType,
            @event.EventStreamType,
            @event.EventStreamId,
            @event.EventType.ToApi(),
            @event.Content,
            @event.Tags,
            @event.NamedTags.Select(tag => tag.ToApi()),
            @event.Occurred,
            @event.Subject,
            @event.Causation?.ToApi(),
            @event.EventSource);

    /// <summary>
    /// Converts a contract <see cref="Contracts.Sequences.EventForEventSourceId"/> to an <see cref="EventForEventSourceId"/>.
    /// </summary>
    /// <param name="event">The contract event to convert.</param>
    /// <returns>The converted event.</returns>
    public static EventForEventSourceId ToApi(this Contracts.Sequences.EventForEventSourceId @event) =>
        new(
            @event.EventSourceId,
            @event.EventSourceType,
            @event.EventStreamType,
            @event.EventStreamId,
            @event.EventType.ToApi(),
            @event.Content,
            @event.Tags,
            @event.Occurred,
            @event.Subject,
            @event.Causation?.ToApi(),
            @event.EventSource);

    /// <summary>
    /// Converts a keyed event source event from the generated contract.
    /// </summary>
    /// <param name="event">The contract event.</param>
    /// <returns>The converted event.</returns>
    public static KeyedEventForEventSourceId ToApi(this Contracts.Sequences.KeyedEventForEventSourceId @event) =>
        new(@event.Event.ToApi(), @event.IdempotencyKey);

    /// <summary>
    /// Converts a keyed named-tag event source event from the generated contract.
    /// </summary>
    /// <param name="event">The contract event.</param>
    /// <returns>The converted event.</returns>
    public static KeyedEventForEventSourceIdWithNamedTags ToApi(this Contracts.Sequences.KeyedEventForEventSourceIdWithNamedTags @event) =>
        new(@event.Event.ToApi(), @event.IdempotencyKey);

    /// <summary>
    /// Drops the named tags of an event, which are carried beside it.
    /// </summary>
    /// <param name="event">The event with its named tags.</param>
    /// <returns>The event without them.</returns>
    public static EventForEventSourceId ToEventForEventSourceId(this EventForEventSourceIdWithNamedTags @event) => new(
        EventSourceId: @event.EventSourceId,
        EventSourceType: @event.EventSourceType,
        EventStreamType: @event.EventStreamType,
        EventStreamId: @event.EventStreamId,
        EventType: @event.EventType,
        Content: @event.Content,
        Tags: @event.Tags,
        Occurred: @event.Occurred,
        Subject: @event.Subject,
        Causation: @event.Causation,
        EventSource: @event.EventSource);
}
