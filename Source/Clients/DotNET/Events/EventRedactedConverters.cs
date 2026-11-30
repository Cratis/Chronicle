// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Represents a <see cref="JsonConverter"/> for <see cref="EventRedacted"/>.
/// </summary>
/// <param name="fixedEventTypes">
/// <see cref="IEventTypes"/> for event type resolution. When not given, the ones in <see cref="EventTypesInScope"/> are used,
/// so one converter, and the serializer options holding it, can serve every event store: each store enters its own scope.
/// </param>
internal class EventRedactedConverters(IEventTypes? fixedEventTypes = null) : JsonConverter<EventRedacted>
{
    IEventTypes EventTypes => fixedEventTypes ?? EventTypesInScope.Current ?? throw new InvalidOperationException("An event was redacted outside of an event store's serialization.");

    /// <inheritdoc/>
    public override EventRedacted? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var eventTypes = EventTypes;
        var content = JsonSerializer.Deserialize<RedactionEventContent>(ref reader, options)!;
        var eventType = eventTypes.HasFor(content.OriginalEventType)
            ? eventTypes.GetClrTypeFor(content.OriginalEventType)
            : typeof(object);

        return new EventRedacted(
            content.Reason,
            eventType,
            content.Occurred,
            content.CorrelationId,
            content.Causation,
            content.CausedBy);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, EventRedacted value, JsonSerializerOptions options)
    {
        var eventTypes = EventTypes;
        var content = new RedactionEventContent(
             value.Reason,
             eventTypes.GetEventTypeFor(value.OriginalEventType).Id,
             value.Occurred,
             value.CorrelationId,
             value.Causation,
             value.CausedBy);

        JsonSerializer.Serialize(writer, content, options);
    }
}
