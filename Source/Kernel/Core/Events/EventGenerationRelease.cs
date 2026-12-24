// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Selects and releases the generation pinned by an observer without persisting delivery-time migrations.
/// </summary>
/// <param name="storage">The event type storage.</param>
/// <param name="eventCompliance">The compliance release boundary.</param>
/// <param name="migrations">The plaintext migration engine.</param>
/// <param name="metadataManager">The strict compliance release boundary.</param>
/// <param name="converter">The schema-guided content converter.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
/// <param name="contentDefaults">The <see cref="IEventContentDefaults"/> that fills what a migration into the pinned generation left absent.</param>
/// <param name="logger">The logger for deliveries held by the encryption key store.</param>
public class EventGenerationRelease(
    IStorage storage,
    IEventCompliance eventCompliance,
    IEventTypeMigrations migrations,
    IJsonSchemaMetadataManager metadataManager,
    IExpandoObjectConverter converter,
    IEventTypeSchemaCache schemaCache,
    IEventContentDefaults? contentDefaults = null,
    ILogger<EventGenerationRelease>? logger = null) : IEventGenerationRelease
{
    readonly ILogger<EventGenerationRelease> _logger = logger ?? NullLogger<EventGenerationRelease>.Instance;
    readonly IEventContentDefaults _contentDefaults = contentDefaults ?? new EventContentDefaults(new TypeFormats());

    enum Audience
    {
        Kernel = 0,
        Forwarding = 1,
        OutsideKernel = 2
    }

    /// <inheritdoc/>
    public Task<AppendedEvent[]> Release(EventStoreName eventStore, IEnumerable<EventType> pins, IDictionary<EventType, EventTypeSchema> schemas, IEnumerable<AppendedEvent> events) =>
        Release(eventStore, new(pins, schemas), events, Audience.Kernel);

    /// <inheritdoc/>
    public Task<AppendedEvent[]> ReleaseStrict(EventStoreName eventStore, IEnumerable<EventType> pins, IDictionary<EventType, EventTypeSchema> schemas, IEnumerable<AppendedEvent> events) =>
        Release(eventStore, new(pins, schemas), events, Audience.Forwarding);

    /// <inheritdoc/>
    public Task<AppendedEvent[]> ReleaseForDelivery(EventStoreName eventStore, IEnumerable<EventType> pins, IDictionary<EventType, EventTypeSchema> schemas, IEnumerable<AppendedEvent> events) =>
        Release(eventStore, new(pins, schemas), events, Audience.OutsideKernel);

    static (string Content, EventHash Hash) GetRevisionContent(AppendedEvent @event, EventType revisionType)
    {
        var revision = @event.Revisions.LastOrDefault();
        if (revision is not null)
        {
            if (revision.EventTypeGeneration != revisionType.Generation || string.IsNullOrEmpty(revision.Content))
            {
                throw new PinnedEventTypeGenerationUnavailable(revisionType);
            }

            return (revision.Content, EventHash.NotSet);
        }

        if (!@event.GenerationalContent.TryGetValue((int)revisionType.Generation.Value, out var content))
        {
            throw new PinnedEventTypeGenerationUnavailable(revisionType);
        }

        return (content, @event.GenerationalHashes.GetValueOrDefault((int)revisionType.Generation.Value, EventHash.NotSet));
    }

    async Task<AppendedEvent[]> Release(EventStoreName eventStore, DeliverySchemas delivery, IEnumerable<AppendedEvent> events, Audience audience)
    {
        var strict = audience == Audience.Forwarding;
        var outsideKernel = audience == Audience.OutsideKernel;
        using var batchScope = strict ? ReleaseKeys.BeginScope() : null;
        var pinsById = delivery.Pins.Distinct().ToDictionary(_ => _.Id);
        var schemas = delivery.Schemas;
        var definitions = new Dictionary<EventTypeId, EventTypeDefinition>();
        var eventTypes = storage.GetEventStore(eventStore).EventTypes;
        var protectedMigrations = new ProtectedEventTypeMigrations(eventTypes, migrations, metadataManager, converter);
        var releasedEvents = new List<AppendedEvent>();
        foreach (var @event in events)
        {
            if (@event.Context.EventType.Id == GlobalEventTypes.Redaction || !pinsById.TryGetValue(@event.Context.EventType.Id, out var pin))
            {
                releasedEvents.AddRange(await ReleaseUnpinned(@event));
                continue;
            }

            if (!definitions.TryGetValue(pin.Id, out var definition))
            {
                definition = await eventTypes.GetDefinition(pin.Id);
                definitions[pin.Id] = definition;
            }

            if (!definition.Generations.Any(_ => _.Generation == pin.Generation) || !schemas.TryGetValue(pin, out var schema))
            {
                throw new PinnedEventTypeGenerationUnavailable(pin);
            }

            try
            {
                releasedEvents.Add(await ReleasePinnedWithHistory(@event, pin, definition, schema.Schema));
            }
            catch (Exception exception) when (outsideKernel && ProtectedContentUnavailable.IsCausedByKeyStore(exception))
            {
                _logger.DeliveryHeldByKeyStore(@event.Context.EventType.Id, @event.Context.SequenceNumber, EventCompliance.DescribeCauses(exception));
                throw new ProtectedContentUnavailable(@event.Context.EventType.Id, @event.Context.SequenceNumber);
            }
        }

        return strict ? await ReleaseKeys.Complete(releasedEvents.ToArray) : releasedEvents.ToArray();

        async Task<AppendedEvent[]> ReleaseUnpinned(AppendedEvent @event)
        {
            if (audience == Audience.Kernel)
            {
                return await eventCompliance.Release([@event], schemas);
            }

            // Erasure can only be established with the schema of the stored generation.
            await eventTypes.EnsureSchemasFor(schemas, [@event]);
            return outsideKernel
                ? await eventCompliance.ReleaseForDelivery([@event], schemas)
                : await eventCompliance.ReleaseStrict([@event], schemas);
        }

        async Task<AppendedEvent> ReleasePinnedWithHistory(AppendedEvent @event, EventType pin, EventTypeDefinition definition, JsonSchema schema)
        {
            using var releaseScope = ReleaseKeys.BeginScope();
            await eventTypes.EnsureSchemasFor(schemas, [@event]);
            var released = await ReleasePinned(@event, eventStore, pin, definition, schema, protectedMigrations, new(schemas, audience));

            // A delivery outside the kernel has its history released, or withheld, together with its content.
            if (!outsideKernel)
            {
                released = strict ? await eventCompliance.ReleaseHistoryStrict(released, schemas) : await eventCompliance.ReleaseHistory(released, schemas);
            }

            return await ReleaseKeys.Complete(() => released);
        }
    }

    async Task<AppendedEvent> ReleasePinned(AppendedEvent @event, EventStoreName eventStore, EventType pin, EventTypeDefinition definition, JsonSchema schema, ProtectedEventTypeMigrations protectedMigrations, ContentDelivery contentDelivery)
    {
        var deliverySource = GetRevisionDeliverySource(@event, definition, pin);
        if (deliverySource.Context.EventType.Generation == pin.Generation)
        {
            var selected = deliverySource with { Context = deliverySource.Context with { EventType = pin } };
            return await ReleaseContent(selected);
        }

        if (!@event.IsRevised && @event.GenerationalContent.TryGetValue((int)pin.Generation.Value, out var storedContent))
        {
            var effective = await schemaCache.GetProtectionSchemaFor(eventStore, pin.Id, pin.Generation, schema);
            var content = converter.ToExpandoObject(JsonNode.Parse(storedContent)!.AsObject(), effective);
            var hash = @event.GenerationalHashes.GetValueOrDefault((int)pin.Generation.Value, EventHash.NotSet);
            var selected = @event with { Content = content, Context = @event.Context with { EventType = pin, Hash = hash } };
            return await ReleaseContent(selected);
        }

        // Migration does not report erasure, so for a delivery outside the kernel establish it from what was stored.
        var established = contentDelivery.Audience == Audience.OutsideKernel ? await ReleaseContent(deliverySource) : null;

        // The migration released the content; fill using the target's effective protection from the same definition.
        var migrated = await ReleaseMigrated(@event, deliverySource, eventStore, pin, definition, protectedMigrations);
        var filled = _contentDefaults.Fill(migrated, GenerationProtectionSchemas.For(definition, pin.Generation));
        return established is null
            ? filled
            : established with { Content = filled.Content, Context = established.Context with { EventType = pin, Hash = EventHash.NotSet } };

        async Task<AppendedEvent> ReleaseContent(AppendedEvent selected)
        {
            if (StoredFutureReleaseScope.IsActive)
            {
                return await eventCompliance.ReleaseReportingErasure(selected, schema);
            }

            return contentDelivery.Audience switch
            {
                Audience.Forwarding => await eventCompliance.ReleaseStrict(selected, schema),
                Audience.OutsideKernel => (await eventCompliance.ReleaseForDelivery([selected], contentDelivery.Schemas)).Single(),
                _ => await eventCompliance.Release(selected, schema)
            };
        }
    }

    async Task<AppendedEvent> ReleaseMigrated(AppendedEvent @event, AppendedEvent deliverySource, EventStoreName eventStore, EventType pin, EventTypeDefinition definition, ProtectedEventTypeMigrations protectedMigrations)
    {
        var source = deliverySource.Context.EventType;
        var sourceSchema = definition.Generations.SingleOrDefault(_ => _.Generation == source.Generation)?.Schema;
        JsonObject protectedContent;
        if (!@event.IsRevised && @event.GenerationalContent.Count > 0)
        {
            var sourceGeneration = @event.Context.AppendedGeneration is { } appended && @event.GenerationalContent.ContainsKey((int)appended.Value)
                ? (int)appended.Value
                : @event.GenerationalContent.Keys.Max();
            source = new(pin.Id, (uint)sourceGeneration);
            protectedContent = JsonNode.Parse(@event.GenerationalContent[sourceGeneration])!.AsObject();
        }
        else
        {
            if (sourceSchema is null)
            {
                throw new PinnedEventTypeGenerationUnavailable(source);
            }

            protectedContent = converter.ToJsonObject(deliverySource.Content, sourceSchema);
        }

        if (!definition.Generations.Any(_ => _.Generation == source.Generation))
        {
            throw new PinnedEventTypeGenerationUnavailable(source);
        }

        var migrated = await protectedMigrations.ReleaseAndMigrateTo(eventStore, @event.Context.Namespace, definition, source, protectedContent, @event.Context.Subject.Value, pin.Generation);
        return @event with { Content = migrated, Context = @event.Context with { EventType = pin, Hash = EventHash.NotSet } };
    }

    AppendedEvent GetRevisionDeliverySource(AppendedEvent @event, EventTypeDefinition definition, EventType pin)
    {
        var revisionGeneration = @event.RevisedGeneration ?? @event.Revisions.LastOrDefault()?.EventTypeGeneration;
        if (revisionGeneration is null || revisionGeneration == @event.Context.EventType.Generation)
        {
            return @event;
        }

        var revisionType = new EventType(pin.Id, revisionGeneration);
        var revisionSchema = definition.Generations.SingleOrDefault(_ => _.Generation == revisionGeneration)?.Schema
            ?? throw new PinnedEventTypeGenerationUnavailable(revisionType);
        var (content, hash) = GetRevisionContent(@event, revisionType);
        return @event with
        {
            Content = converter.ToExpandoObject(JsonNode.Parse(content)!.AsObject(), revisionSchema),
            Context = @event.Context with { EventType = revisionType, Hash = hash }
        };
    }

    readonly record struct DeliverySchemas(IEnumerable<EventType> Pins, IDictionary<EventType, EventTypeSchema> Schemas);

    readonly record struct ContentDelivery(IDictionary<EventType, EventTypeSchema> Schemas, Audience Audience);
}
