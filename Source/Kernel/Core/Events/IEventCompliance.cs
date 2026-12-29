// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Defines a service for applying compliance release to event content.
/// </summary>
public interface IEventCompliance
{
    /// <summary>
    /// Decrypts PII fields in an appended event content payload for a given schema.
    /// </summary>
    /// <param name="event">The <see cref="AppendedEvent"/> to decrypt.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> describing the event payload.</param>
    /// <returns>The event with decrypted content.</returns>
    Task<AppendedEvent> Release(AppendedEvent @event, JsonSchema schema);

    /// <summary>
    /// Decrypts PII fields for a collection of events, skipping events whose type is not in the schema map,
    /// whose subject is null, or whose schema has no compliance metadata.
    /// </summary>
    /// <param name="events">The events to decrypt.</param>
    /// <param name="eventTypeSchemas">Lookup of <see cref="EventTypeSchema"/> keyed by <see cref="EventType"/>.</param>
    /// <returns>Array of events with PII content decrypted where applicable.</returns>
    Task<AppendedEvent[]> Release(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> eventTypeSchemas);

    /// <summary>
    /// Releases protected current content. Values that cannot be released fail the operation unless they were erased.
    /// </summary>
    /// <param name="event">The event to release.</param>
    /// <param name="schema">The content schema.</param>
    /// <returns>The event with released current content.</returns>
    Task<AppendedEvent> ReleaseStrict(AppendedEvent @event, JsonSchema schema);

    /// <summary>
    /// Releases protected current content and history without substituting empty values for release failures.
    /// </summary>
    /// <param name="events">The events to release.</param>
    /// <param name="eventTypeSchemas">The schemas keyed by event type.</param>
    /// <returns>The released events. Erased values are released as empty.</returns>
    Task<AppendedEvent[]> ReleaseStrict(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> eventTypeSchemas);

    /// <summary>
    /// Releases protected history using each payload's generation schema, leaving current content unchanged.
    /// Missing schemas leave their history payloads unchanged.
    /// </summary>
    /// <param name="event">The event with already released current content.</param>
    /// <param name="eventTypeSchemas">The schemas for its stored history generations.</param>
    /// <returns>The event with released history and unchanged current content and metadata.</returns>
    Task<AppendedEvent> ReleaseHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas);

    /// <summary>
    /// Releases protected history without substituting empty values for release failures.
    /// </summary>
    /// <param name="event">The event with already released current content.</param>
    /// <param name="eventTypeSchemas">The schemas for its stored history generations.</param>
    /// <returns>The event with released history and unchanged current content and metadata.</returns>
    Task<AppendedEvent> ReleaseHistoryStrict(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas);

    /// <summary>
    /// Releases current event content and reports confirmed erased paths in that content only.
    /// </summary>
    /// <param name="event">The event to release.</param>
    /// <param name="schema">The content schema.</param>
    /// <returns>The event with released content and erased paths, not an erasure audit.</returns>
    Task<AppendedEvent> ReleaseReportingErasure(AppendedEvent @event, JsonSchema schema) => Release(@event, schema);

    /// <summary>
    /// Releases events for public reads, omitting history for redacted and erased events.
    /// </summary>
    /// <param name="events">The events to release.</param>
    /// <param name="eventTypeSchemas">The schemas keyed by event type.</param>
    /// <returns>The publicly visible events.</returns>
    Task<AppendedEvent[]> ReleaseForPublicRead(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) => Release(events, eventTypeSchemas);

    /// <summary>
    /// Releases current content and reports erased paths, skipping missing schemas and subjects.
    /// </summary>
    /// <param name="events">The events to release.</param>
    /// <param name="eventTypeSchemas">The schemas keyed by event type.</param>
    /// <returns>The events with released content and confirmed erased paths.</returns>
    Task<AppendedEvent[]> ReleaseReportingErasure(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) => Release(events, eventTypeSchemas);

    /// <summary>
    /// Releases stored join history and fills its unprotected defaults using each payload's generation schema.
    /// </summary>
    /// <param name="event">The event with a subject and already released current content.</param>
    /// <param name="eventTypeSchemas">The schemas for its stored history generations.</param>
    /// <returns>The event with released and filled history.</returns>
    internal Task<AppendedEvent> ReleaseJoinHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        ReleaseHistory(@event, eventTypeSchemas);

    /// <summary>
    /// Releases events for a client read, with readable placeholders for erased values.
    /// </summary>
    /// <param name="events">The events to release.</param>
    /// <param name="schemas">The schemas keyed by event type.</param>
    /// <param name="reportErasure">Whether to report the erased paths.</param>
    /// <returns>The released events.</returns>
    /// <remarks>
    /// This and the following members are internal so that the kernel and gRPC can use them, but not the generated substitute assembly.
    /// </remarks>
    internal Task<AppendedEvent[]> ReleaseForClientRead(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> schemas, bool reportErasure = false) =>
        reportErasure ? ReleaseReportingErasure(events, schemas) : ReleaseForPublicRead(events, schemas);

    /// <summary>
    /// Releases events for an observer outside the kernel, with readable placeholders for erased values.
    /// </summary>
    /// <param name="events">The events to release.</param>
    /// <param name="schemas">The schemas keyed by event type.</param>
    /// <returns>The released events.</returns>
    internal Task<AppendedEvent[]> ReleaseForExternalObserver(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> schemas) => Release(events, schemas);

    /// <summary>
    /// Releases the current content of an event for an observer outside the kernel, with readable placeholders for erased values.
    /// </summary>
    /// <param name="event">The event to release.</param>
    /// <param name="schema">The content schema.</param>
    /// <returns>The event with released current content.</returns>
    internal Task<AppendedEvent> ReleaseCurrentForExternalObserver(AppendedEvent @event, JsonSchema schema) => Release(@event, schema);

    /// <summary>
    /// Releases the history of an event for an observer outside the kernel, with readable placeholders for erased values.
    /// </summary>
    /// <param name="event">The event with already released current content.</param>
    /// <param name="schemas">The schemas for its stored history generations.</param>
    /// <returns>The event with released history.</returns>
    internal Task<AppendedEvent> ReleaseHistoryForExternalObserver(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> schemas) => ReleaseHistory(@event, schemas);
}
