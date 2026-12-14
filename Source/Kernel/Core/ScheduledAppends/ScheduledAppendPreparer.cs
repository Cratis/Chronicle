// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// Validates a scheduled append and builds what is stored for it. It is what both <see cref="ScheduledAppendsDelivery"/> and an append
/// that carries schedules use, so a schedule is accepted or refused by the same rules wherever it comes from.
/// </summary>
/// <param name="eventTypes">The event types of the event store.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
/// <param name="eventStore">The event store.</param>
/// <param name="jsonSerializerOptions">The serializer options of the kernel, with the concept converters.</param>
/// <param name="clock">The clock.</param>
public class ScheduledAppendPreparer(
    IEventTypesStorage eventTypes,
    IEventTypeSchemaCache schemaCache,
    EventStoreName eventStore,
    JsonSerializerOptions jsonSerializerOptions,
    TimeProvider clock)
{
    /// <summary>
    /// The longest key accepted, so the idempotency key made of it stays within its limit.
    /// </summary>
    const int MaxKeyLength = 256;

    /// <summary>
    /// Validates a schedule and builds what is stored for it, without storing it.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence the event is appended to.</param>
    /// <param name="key">The caller's key, unique in the event sequence.</param>
    /// <param name="due">When the event is appended.</param>
    /// <param name="event">The event to append.</param>
    /// <param name="causation">The causation chain of the request.</param>
    /// <param name="causedBy">The identity scheduling the append, which the event is appended as.</param>
    /// <param name="correlationId">The correlation of the request.</param>
    /// <returns>The schedule to store, or why it was refused.</returns>
    public async Task<(ScheduledAppend? Schedule, IReadOnlyList<string> Errors)> Prepare(
        string eventSequenceId,
        string key,
        DateTimeOffset due,
        EventToAppend @event,
        IEnumerable<Causation> causation,
        Identity causedBy,
        CorrelationId correlationId)
    {
        var errors = Validate(eventSequenceId, key);
        if (errors.Count == 0)
        {
            errors.AddRange(await ValidateEvent(@event));
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        var payload = JsonSerializer.Serialize(new ScheduledAppendPayload(@event, causation, causedBy, correlationId), jsonSerializerOptions);
        return (
            new ScheduledAppend(
                eventSequenceId,
                key,
                0,
                @event.EventSourceId.Value,
                @event.EventType.ToString(),
                due,
                payload,
                Fingerprint(due, @event),
                ScheduledAppendState.Pending,
                clock.GetUtcNow()),
            []);
    }

    static string Fingerprint(DateTimeOffset due, EventToAppend @event)
    {
        var content = $"{due.UtcTicks}\n{@event.EventSourceType.Value}\n{@event.EventSourceId.Value}\n{@event.eventStreamType.Value}\n{@event.eventStreamId.Value}\n{@event.EventType}\n{@event.Occurred?.UtcTicks}\n{@event.Subject?.Value}\n{@event.EventSource?.Value}\n{string.Join(',', @event.Tags.Select(_ => _.Value))}\n{string.Join(',', @event.NamedTags.Select(_ => $"{_.Name.Value}={_.Value}"))}\n{@event.Content.ToJsonString()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    static List<string> Validate(string eventSequenceId, string key)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(eventSequenceId))
        {
            errors.Add("The event sequence is required.");
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            errors.Add("The key is required.");
        }
        else if (key.Length > MaxKeyLength)
        {
            errors.Add($"The key can be at most {MaxKeyLength} characters.");
        }

        return errors;
    }

    async Task<IEnumerable<string>> ValidateEvent(EventToAppend @event)
    {
        if (!await eventTypes.HasFor(@event.EventType.Id, @event.EventType.Generation))
        {
            return [$"The event type '{@event.EventType}' is not registered."];
        }

        var eventSchema = await eventTypes.GetFor(@event.EventType.Id, @event.EventType.Generation);
        var schemaErrors = eventSchema.Schema.Validate(@event.Content);
        if (schemaErrors.Count > 0)
        {
            return schemaErrors.Select(_ => _.ToString()).ToArray();
        }

        var protectionSchema = await schemaCache.GetProtectionSchemaFor(eventStore, @event.EventType.Id, @event.EventType.Generation, eventSchema.Schema);
        if (protectionSchema.HasSchemaMetadata(SchemaMetadataCategory.Compliance) || protectionSchema.HasSchemaMetadata(SchemaMetadataCategory.Security))
        {
            return [$"The event type '{@event.EventType}' carries personal or protected data, which cannot be held unprotected until it is due."];
        }

        return [];
    }
}
