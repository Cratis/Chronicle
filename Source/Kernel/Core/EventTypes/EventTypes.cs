// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Sequences;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;
using Cratis.Json;
using Cratis.Types;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Represents an implementation of <see cref="IEventTypes"/> for managing kernel event types.
/// </summary>
/// <remarks>
/// Event types resolve on demand because grains can deserialize System events before the Active-stage startup task has registered them (#4643).
/// </remarks>
[Singleton]
public class EventTypes : IEventTypes
{
    readonly JsonSerializerOptions _serializerOptions;
    readonly JsonSchemaExporterOptions _exporterOptions;
    readonly ConcurrentDictionary<Type, JsonSchema> _schemaByType = new();
    readonly ConcurrentDictionary<EventTypeId, Type> _typeByEventTypeId = new();
    readonly ITypes _types;
    readonly IStorage _storage;
    readonly ILogger<EventTypes> _logger;
    readonly TypeFormats _typeFormats = new();
    readonly Func<Type, JsonSchema> _generateSchema;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventTypes"/> class.
    /// </summary>
    /// <param name="types"><see cref="ITypes"/> for discovering event types.</param>
    /// <param name="storage"><see cref="IStorage"/> for working with underlying storage.</param>
    /// <param name="logger"><see cref="ILogger{TCategoryName}"/> for logging.</param>
    public EventTypes(
        ITypes types,
        IStorage storage,
        ILogger<EventTypes> logger)
        : this(types, storage, logger, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EventTypes"/> class with a schema preparation factory.
    /// </summary>
    /// <param name="types">The <see cref="ITypes"/> for discovering types.</param>
    /// <param name="storage">The <see cref="IStorage"/> for storing event types.</param>
    /// <param name="logger">Logger for logging.</param>
    /// <param name="generateSchema">The schema factory, or null to use the production exporter.</param>
    internal EventTypes(
        ITypes types,
        IStorage storage,
        ILogger<EventTypes> logger,
        Func<Type, JsonSchema>? generateSchema)
    {
        _generateSchema = generateSchema ?? GenerateSchema;
        _serializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
            Converters =
            {
                new EnumerableConceptAsJsonConverterFactory(),
                new ConceptAsJsonConverterFactory()
            }
        };

        _exporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = TransformNode
        };

        _types = types;
        _storage = storage;
        _logger = logger;
    }

    /// <inheritdoc/>
    public JsonSchema GetJsonSchema(Type eventType) => _schemaByType.GetOrAdd(eventType, _generateSchema);

    /// <inheritdoc/>
    public Type GetClrTypeFor(EventTypeId eventTypeId) => _typeByEventTypeId.GetOrAdd(eventTypeId, ResolveKernelEventType);

    /// <inheritdoc/>
    public async Task DiscoverAndRegister(EventStoreName eventStore)
    {
        var eventTypes = _types.All
            .Where(SystemSequenceAppendRules.IsKernelEventType)
            .ToArray();

        var isSystemEventStore = eventStore == EventStoreName.System;
        _logger.DiscoveringAndRegistering(eventStore, eventTypes.Length);

        foreach (var eventType in eventTypes)
        {
            var isForAllEventStores = eventType.IsForAllEventStores();

            // Skip event types for the System event store that are for all event stores
            if (isSystemEventStore && isForAllEventStores)
            {
                continue;
            }

            // Skip system-only event types for non-System event stores
            if (!isSystemEventStore && !isForAllEventStores)
            {
                continue;
            }

            var schema = GetJsonSchema(eventType);
            _typeByEventTypeId[eventType.GetEventType().Id] = eventType;

            // Keep the cached schema canonical; storage registration may mutate its own copy.
            await _storage.GetEventStore(eventStore).EventTypes.Register(eventType.GetEventType(), new JsonSchema(schema.Node.DeepClone().AsObject()), EventTypeOwner.Server, EventTypeSource.Code);
        }
    }

    JsonSchema GenerateSchema(Type eventType)
    {
        var schemaNode = _serializerOptions.GetJsonSchemaAsNode(eventType, _exporterOptions);
        return new JsonSchema(schemaNode.AsObject());
    }

    Type ResolveKernelEventType(EventTypeId eventTypeId) => _types.All
        .LastOrDefault(t => SystemSequenceAppendRules.IsKernelEventType(t) && t.GetEventType().Id == eventTypeId) ?? throw new UnknownKernelEventType(eventTypeId);

    JsonNode TransformNode(JsonSchemaExporterContext context, JsonNode schema)
    {
        var type = context.TypeInfo.Type;

        // Handle concept types - redirect to the underlying primitive type's schema
        if (type.IsConcept())
        {
            var underlyingType = type.GetConceptValueType();
            return context.TypeInfo.Options.GetJsonSchemaAsNode(underlyingType, _exporterOptions);
        }

        // Add format for known types
        if (_typeFormats.IsKnown(type) && schema is JsonObject schemaObj)
        {
            schemaObj["format"] = _typeFormats.GetFormatForType(type);
        }

        return schema;
    }
}
