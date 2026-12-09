// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Json;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Converter for SQL Event entities to and from domain models.
/// </summary>
public static class EventEntryConverter
{
    static readonly JsonSerializerOptions _jsonSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters =
        {
            // Geospatial values live as typed CLR values in the event content (ExpandoObject); persist
            // them as GeoJSON so the stored shape matches what is read back through the schema-guided
            // converter, rather than the raw CLR property layout.
            new PointJsonConverter(),
            new LineStringJsonConverter(),
            new PolygonJsonConverter()
        }
    };

    /// <summary>
    /// Gets the options shared by current content and revision history.
    /// </summary>
    internal static JsonSerializerOptions JsonOptions { get; } = _jsonSerializerOptions;

    /// <summary>
    /// Convert from domain models to <see cref="EventEntry"/>.
    /// </summary>
    /// <param name="sequenceNumber">The sequence number.</param>
    /// <param name="eventSourceType">The event source type.</param>
    /// <param name="eventSourceId">The event source identifier.</param>
    /// <param name="eventStreamType">The event stream type.</param>
    /// <param name="eventStreamId">The event stream identifier.</param>
    /// <param name="eventType">The event type.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedByChain">The caused by chain.</param>
    /// <param name="tags">The tags for the event.</param>
    /// <param name="occurred">When the event occurred.</param>
    /// <param name="content">The event content.</param>
    /// <param name="hash">Optional content hash, computed by the kernel.</param>
    /// <param name="subject">Optional subject identifying the compliance target.</param>
    /// <returns>The <see cref="EventEntry"/>.</returns>
    public static EventEntry ToEventEntry(
        EventSequenceNumber sequenceNumber,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        IEnumerable<Tag> tags,
        DateTimeOffset occurred,
        ExpandoObject content,
        EventHash? hash = null,
        Subject? subject = null)
    {
        var contentDict = new Dictionary<string, object>
        {
            { eventType.Generation.ToString(), DefaultedJsonProperties.ForPersistence(content) }
        };

        var contentHashesJson = hash is not null && !string.IsNullOrEmpty(hash.Value)
            ? JsonSerializer.Serialize(
                new Dictionary<string, string> { { ((uint)eventType.Generation).ToString(), hash.Value } },
                _jsonSerializerOptions)
            : string.Empty;

        return new EventEntry
        {
            SequenceNumber = sequenceNumber.Value,
            CorrelationId = correlationId.ToString(),
            Causation = SerializeCausation(causation),
            CausedBy = SerializeCausedBy(causedByChain),
            Type = eventType.Id,
            AppendedGeneration = eventType.Generation.Value,
            Occurred = occurred,
            EventSourceType = eventSourceType,
            EventSourceId = eventSourceId,
            EventStreamType = eventStreamType,
            EventStreamId = eventStreamId,
            Content = JsonSerializer.Serialize(contentDict, _jsonSerializerOptions),
            ContentHashes = contentHashesJson,
            Compensations = new Dictionary<string, string>(),
            Subject = subject?.Value,
            Tags = SerializeTags(tags)
        };
    }

    /// <summary>
    /// Convert from domain models (multi-generation content) to <see cref="EventEntry"/>.
    /// </summary>
    /// <param name="sequenceNumber">The sequence number.</param>
    /// <param name="eventSourceType">The event source type.</param>
    /// <param name="eventSourceId">The event source identifier.</param>
    /// <param name="eventStreamType">The event stream type.</param>
    /// <param name="eventStreamId">The event stream identifier.</param>
    /// <param name="eventType">The event type.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedByChain">The caused by chain.</param>
    /// <param name="tags">The tags for the event.</param>
    /// <param name="occurred">When the event occurred.</param>
    /// <param name="content">The event content per generation.</param>
    /// <param name="contentHashes">Optional hash per generation, computed by the kernel.</param>
    /// <param name="subject">Optional subject identifying the compliance target.</param>
    /// <returns>The <see cref="EventEntry"/>.</returns>
    public static EventEntry ToEventEntry(
        EventSequenceNumber sequenceNumber,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        IEnumerable<Tag> tags,
        DateTimeOffset occurred,
        IDictionary<EventTypeGeneration, ExpandoObject> content,
        IDictionary<EventTypeGeneration, EventHash>? contentHashes = null,
        Subject? subject = null)
    {
        var contentDict = content.ToDictionary(
            kvp => ((uint)kvp.Key).ToString(),
            kvp => (object)DefaultedJsonProperties.ForPersistence(kvp.Value));

        var contentHashesJson = contentHashes is { Count: > 0 }
            ? JsonSerializer.Serialize(
                contentHashes.ToDictionary(kvp => ((uint)kvp.Key).ToString(), kvp => kvp.Value.Value),
                _jsonSerializerOptions)
            : string.Empty;

        return new EventEntry
        {
            SequenceNumber = sequenceNumber.Value,
            CorrelationId = correlationId.ToString(),
            Causation = SerializeCausation(causation),
            CausedBy = SerializeCausedBy(causedByChain),
            Type = eventType.Id,
            AppendedGeneration = eventType.Generation.Value,
            Occurred = occurred,
            EventSourceType = eventSourceType,
            EventSourceId = eventSourceId,
            EventStreamType = eventStreamType,
            EventStreamId = eventStreamId,
            Content = JsonSerializer.Serialize(contentDict, _jsonSerializerOptions),
            ContentHashes = contentHashesJson,
            Compensations = new Dictionary<string, string>(),
            Subject = subject?.Value,
            Tags = SerializeTags(tags)
        };
    }

    /// <summary>
    /// Serializes one generation using the same options as append.
    /// </summary>
    /// <param name="content">The generation content.</param>
    /// <returns>The stored JSON.</returns>
    public static string SerializeContent(ExpandoObject content) => JsonSerializer.Serialize(DefaultedJsonProperties.ForPersistence(content), _jsonSerializerOptions);

    /// <summary>
    /// Serialize a collection of <see cref="Tag">tags</see> to the JSON array form stored on an <see cref="EventEntry"/>.
    /// </summary>
    /// <param name="tags">The tags to serialize.</param>
    /// <returns>The serialized tags - an empty string when there are none.</returns>
    public static string SerializeTags(IEnumerable<Tag> tags)
    {
        var values = tags.Select(tag => tag.Value).ToArray();
        return values.Length == 0 ? string.Empty : JsonSerializer.Serialize(values, EventMetadataJsonContext.Default.TagValues);
    }

    /// <summary>
    /// Serialize a single <see cref="Tag"/> to the JSON string token it has within the stored tags array.
    /// Used for building exact containment filters against the stored form.
    /// </summary>
    /// <param name="tag">The tag to serialize.</param>
    /// <returns>The serialized tag token, including its quotes and any escaping.</returns>
    public static string SerializeTagToken(Tag tag) => JsonSerializer.Serialize(tag.Value, EventMetadataJsonContext.Default.String);

    /// <summary>
    /// Get the <see cref="Tag">tags</see> stored on an <see cref="EventEntry"/>.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <returns>The tags - empty when none were stored.</returns>
    public static IEnumerable<Tag> GetTags(EventEntry entry) =>
        string.IsNullOrEmpty(entry.Tags)
            ? []
            : (JsonSerializer.Deserialize<string[]>(entry.Tags, _jsonSerializerOptions) ?? []).Select(value => new Tag(value)).ToArray();

    /// <summary>
    /// Update the content for a specific event type generation in an <see cref="EventEntry"/>.
    /// </summary>
    /// <param name="entry">The event entry to update.</param>
    /// <param name="generation">The generation to update content for.</param>
    /// <param name="content">The new content.</param>
    public static void UpdateContentForGeneration(EventEntry entry, EventTypeGeneration generation, ExpandoObject content)
    {
        var contentDict = string.IsNullOrEmpty(entry.Content)
            ? new Dictionary<string, JsonElement>()
            : JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(entry.Content, _jsonSerializerOptions) ?? [];

        contentDict[((uint)generation).ToString()] = JsonSerializer.SerializeToElement(DefaultedJsonProperties.ForPersistence(content), _jsonSerializerOptions);
        entry.Content = JsonSerializer.Serialize(contentDict, _jsonSerializerOptions);
    }

    /// <summary>
    /// Update the content hash for a specific event type generation in an <see cref="EventEntry"/>.
    /// </summary>
    /// <param name="entry">The event entry to update.</param>
    /// <param name="generation">The generation to update the hash for.</param>
    /// <param name="hash">The revised content hash.</param>
    public static void UpdateHashForGeneration(EventEntry entry, EventTypeGeneration generation, EventHash hash)
    {
        var hashesByGeneration = string.IsNullOrEmpty(entry.ContentHashes)
            ? new Dictionary<string, string>()
            : JsonSerializer.Deserialize<Dictionary<string, string>>(entry.ContentHashes, _jsonSerializerOptions) ?? [];

        hashesByGeneration[((uint)generation).ToString()] = hash.Value;
        entry.ContentHashes = JsonSerializer.Serialize(hashesByGeneration, _jsonSerializerOptions);
    }

    /// <summary>
    /// Replace all generational content in an <see cref="EventEntry"/>.
    /// </summary>
    /// <param name="entry">The event entry to update.</param>
    /// <param name="content">The new content per generation.</param>
    public static void ReplaceAllGenerationContent(EventEntry entry, IDictionary<EventTypeGeneration, ExpandoObject> content)
    {
        var contentDict = content.ToDictionary(
            kvp => ((uint)kvp.Key).ToString(),
            kvp => (object)DefaultedJsonProperties.ForPersistence(kvp.Value));

        entry.Content = JsonSerializer.Serialize(contentDict, _jsonSerializerOptions);
    }

    /// <summary>
    /// Get the stored content hash for a specific generation.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <param name="generation">The generation to read the hash for.</param>
    /// <returns>The <see cref="EventHash"/> for the generation, or <see cref="EventHash.NotSet"/> when none was stored.</returns>
    public static EventHash GetHashForGeneration(EventEntry entry, EventTypeGeneration generation)
        => GetHashForGeneration(DeserializeHashes(entry), generation);

    /// <summary>
    /// Get the event type from an event entry. Selects the highest available generation so
    /// observers and projections subscribed to a newer generation receive the migrated content
    /// by default — mirrors the MongoDB backend.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <returns>The event type.</returns>
    public static EventType GetEventType(EventEntry entry)
    {
        var highestGeneration = GetHighestGeneration(entry);
        return new EventType(entry.Type, new EventTypeGeneration(highestGeneration), false);
    }

    /// <summary>
    /// Get the highest generation stored in an event entry's content.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <returns>The highest generation number, or 1 if none are stored.</returns>
    public static uint GetHighestGeneration(EventEntry entry)
    {
        if (string.IsNullOrEmpty(entry.Content))
        {
            return EventTypeGeneration.First.Value;
        }

        var contentDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(entry.Content, _jsonSerializerOptions);
        if (contentDict is null || contentDict.Count == 0)
        {
            return EventTypeGeneration.First.Value;
        }

        var highest = contentDict.Keys
            .Select(k => uint.TryParse(k, out var g) ? g : 0u)
            .DefaultIfEmpty(EventTypeGeneration.First.Value)
            .Max();
        return highest == 0u ? EventTypeGeneration.First.Value : highest;
    }

    /// <summary>
    /// Get the content for a specific generation from an event entry.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <param name="generation">The generation to get content for.</param>
    /// <returns>The content as <see cref="ExpandoObject"/>.</returns>
    /// <remarks>
    /// The stored content is a JSON object keyed by generation. The deserialized
    /// <see cref="ExpandoObject"/> must contain CLR-typed values (strings, primitives,
    /// nested <see cref="ExpandoObject"/>, <c language="csharp">object[]</c>) — not <see cref="JsonElement"/> —
    /// because downstream consumers (e.g. <c language="csharp">ExpandoObjectConverter.ToJsonObject</c>) only
    /// know how to project CLR types back to JSON. The default <c language="csharp">JsonSerializer.Deserialize&lt;ExpandoObject&gt;</c>
    /// path leaves nested arrays as <see cref="JsonElement"/>, which silently strips them when
    /// the content is re-projected to JSON.
    /// </remarks>
    public static ExpandoObject GetContentForGeneration(EventEntry entry, EventTypeGeneration generation)
        => GetContentForGeneration(DeserializeGenerationContent(entry), generation);

    /// <summary>
    /// Build a generational content dictionary from the in-memory content map used during event append.
    /// </summary>
    /// <param name="content">The content per generation as ExpandoObjects.</param>
    /// <returns>Dictionary mapping generation number to serialized JSON content string.</returns>
    public static IReadOnlyDictionary<int, string> BuildGenerationalContent(IDictionary<EventTypeGeneration, ExpandoObject> content)
    {
        var result = new Dictionary<int, string>();
        foreach (var (generation, expandoContent) in content)
        {
            result[(int)generation.Value] = SerializeContent(expandoContent);
        }

        return result;
    }

    /// <summary>
    /// Get all generational content from an event entry as a dictionary keyed by generation number.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <returns>Dictionary mapping generation number to serialized JSON content.</returns>
    public static IReadOnlyDictionary<int, string> GetAllGenerationalContent(EventEntry entry)
        => GetAllGenerationalContent(DeserializeGenerationContent(entry));

    /// <summary>
    /// Get the causation chain from an event entry.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <returns>The causation chain.</returns>
    public static IEnumerable<Causation> GetCausation(EventEntry entry)
    {
        if (string.IsNullOrEmpty(entry.Causation))
        {
            return [];
        }

        return JsonSerializer.Deserialize<IEnumerable<Causation>>(entry.Causation, _jsonSerializerOptions) ?? [];
    }

    /// <summary>
    /// Get the caused by chain from an event entry.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <returns>The caused by chain.</returns>
    public static IEnumerable<IdentityId> GetCausedBy(EventEntry entry)
    {
        if (string.IsNullOrEmpty(entry.CausedBy))
        {
            return [];
        }

        var identityStrings = JsonSerializer.Deserialize<IEnumerable<string>>(entry.CausedBy, _jsonSerializerOptions) ?? [];
        return identityStrings.Select(id => new IdentityId(Guid.Parse(id)));
    }

    /// <summary>
    /// Create the serialized redaction content in generation-keyed format, matching the MongoDB storage pattern.
    /// </summary>
    /// <param name="originalEventTypeId">The original event type identifier before redaction.</param>
    /// <param name="reason">The reason for the redaction.</param>
    /// <param name="correlationId">The correlation identifier of the redaction operation.</param>
    /// <param name="causation">The causation chain for the redaction.</param>
    /// <param name="causedByChain">The identity chain that caused the redaction.</param>
    /// <param name="occurred">When the redaction occurred.</param>
    /// <returns>Serialized JSON string with generation "1" key wrapping the redaction content.</returns>
    public static string CreateRedactionContent(
        string originalEventTypeId,
        RedactionReason reason,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        DateTimeOffset occurred)
    {
        var content = RedactionEventContent.FromOriginal(reason, new EventTypeId(originalEventTypeId), occurred, correlationId, causation, causedByChain).ToPayload();

        var contentWrapper = new Dictionary<string, object>
        {
            { EventTypeGeneration.First.ToString(), content }
        };

        return JsonSerializer.Serialize(contentWrapper, _jsonSerializerOptions);
    }

    /// <summary>
    /// Build replacement content from an original SQL event entry.
    /// </summary>
    /// <param name="original">The event to redact.</param>
    /// <param name="reason">The redaction reason.</param>
    /// <returns>Serialized redaction content with the original context and no causation property values.</returns>
    public static string CreateRedactionContent(EventEntry original, RedactionReason reason)
    {
        var content = RedactionEventContent.FromOriginal(
            reason,
            original.Type,
            original.Occurred,
            new CorrelationId(Guid.Parse(original.CorrelationId)),
            GetCausation(original),
            GetCausedBy(original));
        var contentWrapper = new Dictionary<string, object>
        {
            { EventTypeGeneration.First.ToString(), content.ToPayload() }
        };
        return JsonSerializer.Serialize(contentWrapper, _jsonSerializerOptions);
    }

    /// <summary>
    /// Serialize a causation chain to JSON.
    /// </summary>
    /// <param name="causation">The causation chain to serialize.</param>
    /// <returns>Serialized JSON string.</returns>
    public static string SerializeCausation(IEnumerable<Causation> causation) =>
        JsonSerializer.Serialize(causation, EventMetadataJsonContext.Default.CausationChain);

    /// <summary>
    /// Serialize a caused-by identity chain to JSON.
    /// </summary>
    /// <param name="causedByChain">The identity chain to serialize.</param>
    /// <returns>Serialized JSON string.</returns>
    public static string SerializeCausedBy(IEnumerable<IdentityId> causedByChain) =>
        JsonSerializer.Serialize(causedByChain.Select(id => id.ToString()), EventMetadataJsonContext.Default.IdentityValues);

    /// <summary>
    /// Gets the <see cref="EventSourceName"/> of a stored event.
    /// </summary>
    /// <param name="entry">The stored <see cref="EventEntry"/>.</param>
    /// <returns>The stored name, or <see cref="EventSourceName.NotSet"/> for an event not appended through an event source, including events stored before event sources existed.</returns>
    public static EventSourceName ToEventSourceName(EventEntry entry) =>
        string.IsNullOrEmpty(entry.EventSource) ? EventSourceName.NotSet : new EventSourceName(entry.EventSource);

    /// <summary>
    /// Get the <see cref="Subject"/> from an event entry, falling back to the event source id when no explicit subject was stored.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <returns>The <see cref="Subject"/> identifying the compliance target.</returns>
    /// <remarks>
    /// Mirrors the invariant upheld by the MongoDB converter — <see cref="EventContext.Subject"/> is always set, defaulting
    /// to the event source id when no explicit subject was stored. Events appended before subjects existed have no stored value.
    /// </remarks>
    public static Subject GetSubject(EventEntry entry) =>
        string.IsNullOrEmpty(entry.Subject) ? new Subject(entry.EventSourceId.Value) : new Subject(entry.Subject);

    /// <summary>
    /// Get the generation a default read of an event entry delivers. A revised event is read from its
    /// revision, at the revision's generation, matching the MongoDB and InMemory backends; every other
    /// event is read at its highest stored generation.
    /// </summary>
    /// <param name="entry">The event entry.</param>
    /// <returns>The generation to read.</returns>
    public static uint GetReadGeneration(EventEntry entry)
        => GetReadGeneration(entry, DeserializeGenerationContent(entry));

    /// <summary>
    /// Convert an <see cref="EventEntry"/> to an <see cref="AppendedEvent"/>.
    /// </summary>
    /// <param name="entry">The <see cref="EventEntry"/> to convert.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the event belongs to.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the event belongs to.</param>
    /// <param name="identityStorage">The <see cref="IIdentityStorage"/> for resolving the caused by chain.</param>
    /// <param name="namedTags">The named tags hydrated for this event.</param>
    /// <returns>The converted <see cref="AppendedEvent"/>.</returns>
    public static Task<AppendedEvent> ToAppendedEvent(
        EventEntry entry,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IIdentityStorage identityStorage,
        IReadOnlyCollection<NamedTag>? namedTags = null)
        => ToAppendedEvent(entry, eventStore, @namespace, identityStorage, namedTags, DeserializeGenerationContent(entry));

    /// <summary>
    /// Converts stored event content using its registered generation schema.
    /// </summary>
    /// <param name="entry">The stored event.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="identityStorage">The identity storage.</param>
    /// <param name="namedTags">The named tags.</param>
    /// <param name="resolveSchema">Resolves a generation schema within the current read.</param>
    /// <param name="converter">The schema-aware JSON converter.</param>
    /// <returns>The appended event.</returns>
    public static async Task<AppendedEvent> ToAppendedEvent(
        EventEntry entry,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IIdentityStorage identityStorage,
        IReadOnlyCollection<NamedTag>? namedTags,
        Func<EventType, Task<Cratis.Chronicle.Schemas.JsonSchema?>> resolveSchema,
        Cratis.Chronicle.Json.IExpandoObjectConverter converter)
    {
        var content = DeserializeGenerationContent(entry);
        var result = await ToAppendedEvent(entry, eventStore, @namespace, identityStorage, namedTags, content);
        if (result.Context.EventType.Id == GlobalEventTypes.Redaction)
        {
            return result;
        }
        var schema = await resolveSchema(result.Context.EventType);
        if (schema is null)
        {
            return result;
        }
        if (content?.TryGetValue(result.Context.EventType.Generation.ToString(), out var element) != true)
        {
            return result;
        }
        return result with { Content = converter.ToExpandoObject(ToJsonObject(element), schema) };
    }

    static JsonObject ToJsonObject(JsonElement element)
    {
        JsonNode? node = element.ValueKind switch
        {
            JsonValueKind.Object => JsonObject.Create(element),
            JsonValueKind.Array => JsonArray.Create(element),
            _ => JsonValue.Create(element)
        };

        // Keep the same AsObject() failures for non-object stored content.
        return node!.AsObject();
    }

    static ExpandoObject GetContentForGeneration(Dictionary<string, JsonElement>? contentDict, EventTypeGeneration generation)
    {
        if (contentDict?.TryGetValue(generation.ToString(), out var contentElement) == true && contentElement.ValueKind == JsonValueKind.Object)
        {
            return ConvertJsonObjectToExpando(contentElement);
        }

        return new ExpandoObject();
    }

    static Dictionary<int, string> GetAllGenerationalContent(Dictionary<string, JsonElement>? contentDict)
    {
        if (contentDict is null)
        {
            return new Dictionary<int, string>();
        }

        var result = new Dictionary<int, string>();
        foreach (var (key, value) in contentDict)
        {
            if (int.TryParse(key, out var generation))
            {
                result[generation] = value.GetRawText();
            }
        }

        return result;
    }

    static uint GetReadGeneration(EventEntry entry, Dictionary<string, JsonElement>? contentDict)
    {
        if (contentDict is null)
        {
            return EventTypeGeneration.First.Value;
        }

        if (IsReadFromRevision(entry, contentDict, out var revised))
        {
            return revised;
        }

        var highest = contentDict.Keys
            .Select(k => uint.TryParse(k, out var g) ? g : 0u)
            .DefaultIfEmpty(EventTypeGeneration.First.Value)
            .Max();
        return highest == 0u ? EventTypeGeneration.First.Value : highest;
    }

    static async Task<AppendedEvent> ToAppendedEvent(
        EventEntry entry,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IIdentityStorage identityStorage,
        IReadOnlyCollection<NamedTag>? namedTags,
        Dictionary<string, JsonElement>? contentDict)
    {
        var eventType = new EventType(entry.Type, new EventTypeGeneration(GetReadGeneration(entry, contentDict)), false);
        var content = GetContentForGeneration(contentDict, eventType.Generation);
        var hashes = DeserializeHashes(entry);
        var causation = GetCausation(entry);
        var causedBy = GetCausedBy(entry);

        var eventContext = new EventContext(
            eventType,
            entry.EventSourceType,
            entry.EventSourceId,
            entry.EventStreamType,
            entry.EventStreamId,
            new EventSequenceNumber(entry.SequenceNumber),
            entry.Occurred,
            eventStore,
            @namespace,
            new CorrelationId(Guid.Parse(entry.CorrelationId)),
            causation,
            await identityStorage.GetFor(causedBy),
            GetTags(entry),
            GetHashForGeneration(hashes, eventType.Generation),
            Subject: GetSubject(entry))
        {
            NamedTags = namedTags ?? [],
            EventSource = ToEventSourceName(entry),
            CompensationFor = entry.CompensationFor is { } compensationFor ? new EventSequenceNumber(compensationFor) : null,
            AppendedGeneration = entry.AppendedGeneration is { } appended ? new EventTypeGeneration(appended) : null
        };

        return new AppendedEvent(eventContext, content)
        {
            GenerationalContent = RevisionHistory.Merge(GetAllGenerationalContent(contentDict), RevisionHistory.OriginalGenerations(entry)),
            GenerationalHashes = RevisionHistory.Merge(hashes.Where(_ => int.TryParse(_.Key, out var generation) && generation > 0).ToDictionary(_ => int.Parse(_.Key), _ => new EventHash(_.Value)), RevisionHistory.OriginalHashes(entry)),
            RevisedGeneration = entry.RevisedGeneration is { } revised ? new EventTypeGeneration(revised) : null,
            Revisions = entry.Revisions is null ? [] : await RevisionHistory.Restore(entry, identityStorage),
            OriginalContent = RevisionHistory.Original(entry)
        };
    }

    static ExpandoObject ConvertJsonObjectToExpando(JsonElement element)
    {
        var expando = new ExpandoObject();
        var dictionary = (IDictionary<string, object?>)expando;
        foreach (var property in element.EnumerateObject())
        {
            dictionary[property.Name] = ConvertJsonElementToClrValue(property.Value);
        }
        return expando;
    }

    static Dictionary<string, JsonElement>? DeserializeGenerationContent(EventEntry entry)
    {
        if (string.IsNullOrEmpty(entry.Content))
        {
            return null;
        }

        var contentDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(entry.Content, _jsonSerializerOptions);
        return contentDict is null || contentDict.Count == 0 ? null : contentDict;
    }

    static Dictionary<string, string> DeserializeHashes(EventEntry entry) => string.IsNullOrEmpty(entry.ContentHashes)
        ? []
        : JsonSerializer.Deserialize<Dictionary<string, string>>(entry.ContentHashes, _jsonSerializerOptions) ?? [];

    static EventHash GetHashForGeneration(Dictionary<string, string> hashes, EventTypeGeneration generation) =>
        hashes.TryGetValue(((uint)generation).ToString(), out var hash) ? new EventHash(hash) : EventHash.NotSet;

    static bool IsReadFromRevision(EventEntry entry, Dictionary<string, JsonElement> contentDict, out uint revised)
    {
        revised = entry.RevisedGeneration ?? 0u;
        return entry.Type != GlobalEventTypes.Redaction
            && entry.RevisedGeneration is not null
            && contentDict.TryGetValue(revised.ToString(), out var revisedContent)
            && revisedContent.ValueKind == JsonValueKind.Object;
    }

    static object? ConvertJsonElementToClrValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => ConvertJsonObjectToExpando(element),
        JsonValueKind.Array => ConvertJsonArrayToClrValues(element),
        _ => ConvertJsonScalarToClrValue(element)
    };

    static object? ConvertJsonScalarToClrValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => ConvertJsonNumberToClrValue(element),
        JsonValueKind.True or JsonValueKind.False => element.GetBoolean(),
        _ => null
    };

    static object?[] ConvertJsonArrayToClrValues(JsonElement element)
    {
        var items = new List<object?>();
        foreach (var item in element.EnumerateArray())
        {
            items.Add(ConvertJsonElementToClrValue(item));
        }

        return items.ToArray();
    }

    static object ConvertJsonNumberToClrValue(JsonElement element)
    {
        if (element.TryGetInt64(out var l))
        {
            return l;
        }

        if (element.TryGetUInt64(out var unsigned))
        {
            return unsigned;
        }

        return element.TryGetDecimal(out var decimalValue) ? decimalValue : element.GetDouble();
    }
}
