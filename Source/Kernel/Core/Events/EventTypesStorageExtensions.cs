// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Extension methods for resolving the schema an event was stored with.
/// </summary>
public static class EventTypesStorageExtensions
{
    /// <summary>
    /// Registration replaces the cached definition. Keying misses by that snapshot automatically invalidates
    /// negative lookups when a generation is registered, without retaining obsolete definitions.
    /// </summary>
    static readonly ConditionalWeakTable<EventTypeDefinition, ConcurrentDictionary<EventTypeGeneration, bool>> _registrations = new();

    /// <summary>
    /// Make sure the schemas hold the schema of the exact event type - including its generation - of every event.
    /// </summary>
    /// <param name="eventTypes">The <see cref="IEventTypesStorage"/> to load missing schemas from.</param>
    /// <param name="schemas">The schemas resolved so far, keyed by the event type stored on the events. Missing entries are added.</param>
    /// <param name="events">The <see cref="AppendedEvent">events</see> that are about to be released.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Compliance metadata is read from the schema of the generation an event was stored at, and a stream holds events
    /// of every generation the event type has had. A schema is therefore resolved for the stored generation rather
    /// than for the latest, and only once per event type and generation - later batches find it in <paramref name="schemas"/>.
    /// </remarks>
    public static async Task EnsureSchemasFor(
        this IEventTypesStorage eventTypes,
        IDictionary<EventType, EventTypeSchema> schemas,
        IEnumerable<AppendedEvent> events)
    {
        // A redaction marker is not a registered event type and carries no compliance metadata, so it is never looked
        // up - otherwise every batch holding one would query storage again for a schema that does not exist.
        var missing = events
            .SelectMany(HistoryEventTypesFor)
            .Where(_ => _.Id != GlobalEventTypes.Redaction)
            .Distinct()
            .Where(_ => !schemas.ContainsKey(_))
            .ToArray();

        if (missing.Length == 0)
        {
            return;
        }

        foreach (var group in missing.GroupBy(type => type.Id))
        {
            foreach (var schema in await GetRegisteredSchemas(eventTypes, group))
            {
                schemas[schema.Type] = schema;
            }
        }
    }

    /// <summary>
    /// Get the schema of the exact event type - including its generation - an event was stored with.
    /// </summary>
    /// <param name="eventTypes">The <see cref="IEventTypesStorage"/> to load the schema from.</param>
    /// <param name="eventType">The <see cref="EventType"/> stored on the event.</param>
    /// <returns>The <see cref="JsonSchema"/> of that generation, or null if the event type is not stored.</returns>
    public static async Task<JsonSchema?> GetStoredSchemaFor(this IEventTypesStorage eventTypes, EventType eventType)
    {
        var stored = await eventTypes.GetFor([eventType]);
        return stored.FirstOrDefault(_ => _.Type.Id == eventType.Id && _.Type.Generation == eventType.Generation)?.Schema;
    }

    /// <summary>
    /// Loads the exact schema for historical content, returning no schema if its type or generation is no longer registered.
    /// </summary>
    /// <param name="eventTypes">The event types storage.</param>
    /// <param name="eventType">The type and generation of the stored content.</param>
    /// <returns>The exact schema, or null if it is not registered.</returns>
    internal static async Task<JsonSchema?> FindStoredSchemaFor(this IEventTypesStorage eventTypes, EventType eventType)
    {
        try
        {
            return (await eventTypes.GetFor(eventType.Id, eventType.Generation).ConfigureAwait(false)).Schema;
        }
        catch (Exception exception) when (exception is MissingEventSchemaForEventType or UnknownEventType)
        {
            return null;
        }
    }

    static async Task<IEnumerable<EventTypeSchema>> GetRegisteredSchemas(IEventTypesStorage eventTypes, IGrouping<EventTypeId, EventType> missing)
    {
        // An event stored under a type that is no longer registered (a retired type whose events remain in the log) has no
        // schema and therefore no compliance metadata. It is released as it was stored; failing here would make every read
        // of a stream that holds one - including a read of the whole stream - fail with it.
        EventTypeDefinition definition;
        try
        {
            definition = await eventTypes.GetDefinition(missing.Key);
        }
        catch (Exception exception) when (exception is MissingEventSchemaForEventType or UnknownEventType)
        {
            // MongoDB and SQL report an absent type registration as UnknownEventType; any other storage error still fails the read.
            return [];
        }

        // A storage that knows no definition for the type has no registered schema to offer.
        if (definition is null) return [];

        var registrations = _registrations.GetValue(definition, _ => new());
        var registered = missing.Where(type => registrations.GetOrAdd(type.Generation, static (generation, snapshot) => snapshot.Generations.Any(candidate => candidate.Generation == generation), definition)).ToArray();
        if (registered.Length == 0) return [];

        // GetFor can substitute an absent generation. Only ask for registrations from the cached definition.
        return (await eventTypes.GetFor(registered)).Where(schema => registered.Contains(schema.Type));
    }

    static IEnumerable<EventType> HistoryEventTypesFor(AppendedEvent @event)
    {
        var id = @event.Context.EventType.Id;
        yield return @event.Context.EventType;
        foreach (var generation in @event.GenerationalContent.Keys)
        {
            yield return new(id, (uint)generation);
        }

        if (!string.IsNullOrEmpty(@event.OriginalContent))
        {
            yield return new(id, EventTypeGeneration.First);
        }

        foreach (var revision in @event.Revisions)
        {
            yield return new(id, revision.EventTypeGeneration);
        }
    }
}
