// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Orleans.Serialization;
using Orleans.Serialization.Buffers;
using Orleans.Serialization.Cloning;
using Orleans.Serialization.Serializers;
using Orleans.Serialization.WireProtocol;

namespace Cratis.Chronicle.Setup.Serialization;

/// <summary>
/// Represents a serializer for appended events.
/// </summary>
/// <remarks>
/// Runs on the Orleans serialization hot path for every <see cref="AppendedEvent"/> that crosses a grain or
/// silo boundary. The write side resolves the schema through the silo-wide <see cref="IEventTypeSchemaCache"/>,
/// which is evicted whenever an event type is re-registered; the read side caches the parsed schema per unique
/// schema text, which needs no eviction since a changed schema is a different key.
/// </remarks>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/>.</param>
/// <param name="expandoObjectConverter">The <see cref="IExpandoObjectConverter"/>.</param>
/// <param name="schemaCache">The <see cref="IEventTypeSchemaCache"/> to resolve event type schemas from.</param>
/// <param name="codecProvider">The <see cref="ICodecProvider"/> that writes the event's context and bookkeeping.</param>
internal sealed class AppendedEventSerializer(
    JsonSerializerOptions jsonSerializerOptions,
    IExpandoObjectConverter expandoObjectConverter,
    IEventTypeSchemaCache schemaCache,
    ICodecProvider codecProvider) : IGeneralizedCodec, IGeneralizedCopier, ITypeFilter
{
    readonly ConcurrentDictionary<string, JsonSchema> _schemasBySchemaJson = new();

    /// <summary>
    /// Gets the number of distinct schema texts retained by this serializer.
    /// </summary>
    internal int CachedSchemaCount => _schemasBySchemaJson.Count;

    /// <inheritdoc/>
    public object? DeepCopy(object? input, CopyContext context) => input;

    /// <inheritdoc/>
    public bool IsSupportedType(Type type) => type == typeof(AppendedEvent);

    /// <inheritdoc/>
    public bool? IsTypeAllowed(Type type)
    {
        if (type == typeof(AppendedEvent))
        {
            return true;
        }
        return null;
    }

    /// <inheritdoc/>
    public object ReadValue<TInput>(ref Reader<TInput> reader, Field field)
    {
        var envelope = codecProvider.GetCodec<AppendedEventEnvelope>().ReadValue(ref reader, field)!;
        var contentAsJson = (JsonObject)JsonNode.Parse(envelope.Content)!;
        var schema = _schemasBySchemaJson.GetOrAdd(envelope.Schema, JsonSchema.FromJson);
        var contentAsExpando = expandoObjectConverter.ToExpandoObject(contentAsJson, schema);
        return new AppendedEvent(envelope.Context, contentAsExpando)
        {
            OriginalContent = envelope.OriginalContent,
            Revisions = envelope.Revisions,
            GenerationalContent = envelope.GenerationalContent,
            GenerationalHashes = envelope.GenerationalHashes,
            RevisedGeneration = envelope.RevisedGeneration,
            HistoryWithheld = envelope.HistoryWithheld
        };
    }

    /// <inheritdoc/>
    public void WriteField<TBufferWriter>(ref Writer<TBufferWriter> writer, uint fieldIdDelta, [AllowNull] Type expectedType, [AllowNull] object? value)
        where TBufferWriter : IBufferWriter<byte>
    {
        var appendedEvent = (AppendedEvent)value!;
        var schemaJson = schemaCache.GetSchemaJsonFor(
            appendedEvent.Context.EventStore,
            appendedEvent.Context.EventType.Id,
            appendedEvent.Context.EventType.Generation);

        var envelope = new AppendedEventEnvelope(
            appendedEvent.Context,
            JsonSerializer.Serialize(appendedEvent.Content, jsonSerializerOptions),
            schemaJson,
            appendedEvent.OriginalContent,
            [.. appendedEvent.Revisions],
            new Dictionary<int, string>(appendedEvent.GenerationalContent),
            new Dictionary<int, EventHash>(appendedEvent.GenerationalHashes),
            appendedEvent.RevisedGeneration,
            appendedEvent.HistoryWithheld);
        codecProvider.GetCodec<AppendedEventEnvelope>().WriteField(ref writer, fieldIdDelta, typeof(AppendedEventEnvelope), envelope);
    }
}
