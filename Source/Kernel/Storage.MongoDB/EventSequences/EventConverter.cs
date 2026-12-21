// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using MongoDB.Bson;
using ConceptsEventRevision = Cratis.Chronicle.Concepts.Events.EventRevision;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IEventConverter"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EventConverter"/> class.
/// </remarks>
/// <param name="eventStoreName"><see cref="EventStoreName"/> the converter is for.</param>
/// <param name="eventStoreNamespace"><see cref="EventStoreNamespaceName"/> the converter is for.</param>
/// <param name="eventTypesStorage"><see cref="IEventTypesStorage"/> for event schemas.</param>
/// <param name="identityStorage"><see cref="IIdentityStorage"/>.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting between json and expando object.</param>
public class EventConverter(
    EventStoreName eventStoreName,
    EventStoreNamespaceName eventStoreNamespace,
    IEventTypesStorage eventTypesStorage,
    IIdentityStorage identityStorage,
    Json.IExpandoObjectConverter expandoObjectConverter) : IEventConverter
{
    /// <inheritdoc/>
    public async Task<AppendedEvent> ToAppendedEvent(Event @event)
    {
        // Older markers can still carry revisions or hashes from before redaction.
        if (@event.Type == GlobalEventTypes.Redaction)
        {
            @event = @event with { Revisions = [], ContentHashes = new Dictionary<string, string>() };
        }

        var generationalContent = BuildGenerationalContent(@event);
        var (eventType, generationKey, content) = ExtractContent(@event, generationalContent);
        var hash = ExtractHash(@event, generationKey);
        var resolvedContent = await ResolveContent(eventType, content);
        var revisions = await ResolveRevisions(@event);

        var originalContent = @event.Revisions.Any() && @event.Content.TryGetValue(EventTypeGeneration.First.ToString(), out var originalBson)
            ? EventContentBson.ToJson(originalBson)
            : string.Empty;

        return new AppendedEvent(
            new(
                eventType,
                @event.EventSourceType,
                @event.EventSourceId,
                @event.EventStreamType,
                @event.EventStreamId,
                @event.SequenceNumber,
                @event.Occurred,
                eventStoreName,
                eventStoreNamespace,
                @event.CorrelationId,
                @event.Causation,
                await identityStorage.GetFor(@event.CausedBy),
                @event.Tags.Select(_ => new Tag(_)).ToArray(),
                hash,
                Subject: @event.Subject?.IsSet == true ? @event.Subject : new Subject(@event.EventSourceId.Value))
            {
                NamedTags = (@event.NamedTags ?? []).Select(tag => new NamedTag(new TagName(tag.Name), tag.Value)).ToArray(),
                EventSource = @event.EventSource ?? EventSourceName.NotSet,
                CompensationFor = @event.CompensationFor,
                AppendedGeneration = @event.AppendedGeneration is { } appended ? new EventTypeGeneration(appended) : null
            },
            resolvedContent)
        {
            OriginalContent = originalContent,
            Revisions = revisions,
            GenerationalContent = generationalContent,
            GenerationalHashes = @event.ContentHashes.Where(_ => int.TryParse(_.Key, out var generation) && generation > 0).ToDictionary(_ => int.Parse(_.Key), _ => new EventHash(_.Value))
        };
    }

    static EventHash ExtractHash(Event @event, string generationKey)
    {
        if (@event.Revisions.Any())
        {
            var latest = @event.Revisions.Last();
            var key = latest.EventTypeGeneration.ToString();
            return latest.ContentHashes.TryGetValue(key, out var hv) ? new EventHash(hv) : EventHash.NotSet;
        }

        return @event.ContentHashes.TryGetValue(generationKey, out var hashValue) ? new EventHash(hashValue) : EventHash.NotSet;
    }

    static JsonObject ParseContent(IDictionary<string, BsonDocument> content, string generationKey)
        => EventContentBson.ToJsonObject(content[generationKey]);

    static ExpandoObject ConvertToRawExpandoObject(JsonObject document)
    {
        var result = new ExpandoObject();
        var dict = (IDictionary<string, object?>)result;
        foreach (var (key, value) in document)
            dict[key] = ConvertJsonNodeToClrType(value);
        return result;
    }

    static object? ConvertJsonNodeToClrType(JsonNode? node) => node switch
    {
        null => null,
        JsonObject obj => ConvertToRawExpandoObject(obj),
        JsonArray array => array.Select(ConvertJsonNodeToClrType).ToArray(),
        JsonValue value when value.TryGetValue<bool>(out var b) => b,
        JsonValue value when value.TryGetValue<long>(out var l) => l,
        JsonValue value when value.TryGetValue<ulong>(out var u) => u,
        JsonValue value when value.TryGetValue<double>(out var d) => d,
        JsonValue value when value.TryGetValue<decimal>(out var decimalValue) => decimalValue,
        JsonValue value when value.TryGetValue<string>(out var s) => s,
        _ => node.ToString()
    };

    static Dictionary<int, string> BuildGenerationalContent(Event @event)
    {
        var result = new Dictionary<int, string>();
        foreach (var (key, value) in @event.Content)
        {
            if (int.TryParse(key, out var generation))
                result[generation] = EventContentBson.ToJson(value);
        }
        return result;
    }

    static bool CanReuseRenderedContent(BsonValue value) => value switch
    {
        BsonDecimal128 => false,
        BsonDocument document => document.Elements.All(element => CanReuseRenderedContent(element.Value)),
        BsonArray array => array.All(CanReuseRenderedContent),
        _ => true
    };

    (EventType EventType, string GenerationKey, JsonObject Content) ExtractContent(Event @event, Dictionary<int, string> generationalContent)
    {
        if (@event.Revisions.Any())
        {
            var latest = @event.Revisions.Last();
            var revisionKey = latest.EventTypeGeneration.ToString();
            return (new EventType(@event.Type, latest.EventTypeGeneration, false), revisionKey, ParseContent(latest.Content, revisionKey));
        }

        // Use the highest available generation's content so that observers and projections
        // that consume a newer generation receive the migrated content by default.
        var highestGeneration = @event.Content.Keys
            .Select(k => int.TryParse(k, out var g) ? g : 0)
            .DefaultIfEmpty(1)
            .Max();
        var generationKey = highestGeneration.ToString();
        var eventType = new EventType(@event.Type, new EventTypeGeneration((uint)highestGeneration), false);
        var content = CanReuseRenderedContent(@event.Content[generationKey]) && generationalContent.TryGetValue(highestGeneration, out var json)
            ? JsonNode.Parse(json)!.AsObject()
            : ParseContent(@event.Content, generationKey);
        return (eventType, generationKey, content);
    }

    async Task<ExpandoObject> ResolveContent(EventType eventType, JsonObject content)
    {
        // Redaction events store their content as RedactionEventContent (with EventTypeId as a
        // string), but the registered EventRedacted schema uses Type for OriginalEventType.
        // Using the schema-based converter would produce null for that field and potentially
        // throw for array fields whose schema carries no item type info.  Raw conversion
        // preserves every field exactly as stored.
        if (eventType.Id == GlobalEventTypes.Redaction)
            return ConvertToRawExpandoObject(content);

        if (!await eventTypesStorage.HasFor(eventType.Id, eventType.Generation))
            return ConvertToRawExpandoObject(content);

        var schema = await eventTypesStorage.GetFor(eventType.Id, eventType.Generation);
        return expandoObjectConverter.ToExpandoObject(content, schema.Schema);
    }

    async Task<IEnumerable<ConceptsEventRevision>> ResolveRevisions(Event @event)
    {
        var result = new List<ConceptsEventRevision>();
        foreach (var revision in @event.Revisions)
        {
            var causedBy = await identityStorage.GetFor([revision.CausedBy]);
            var revisionKey = revision.EventTypeGeneration.ToString();
            var revisionContentJson = revision.Content.TryGetValue(revisionKey, out var contentBson)
                ? EventContentBson.ToJson(contentBson)
                : string.Empty;

            result.Add(new ConceptsEventRevision(
                revision.EventTypeGeneration,
                revision.CorrelationId,
                revision.Causation,
                causedBy,
                revision.Occurred,
                revisionContentJson));
        }

        return result;
    }
}
