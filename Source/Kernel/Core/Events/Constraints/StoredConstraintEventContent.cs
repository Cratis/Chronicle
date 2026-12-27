// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Releases stored constraint inputs with the same subject and schema as reindexing.
/// </summary>
/// <param name="eventStore">The event store.</param>
/// <param name="namespace">The namespace.</param>
/// <param name="eventTypes">The schemas to read.</param>
/// <param name="metadata">The compliance metadata manager.</param>
/// <param name="converter">The content converter.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
public class StoredConstraintEventContent(EventStoreName eventStore, EventStoreNamespaceName @namespace, IEventTypesStorage eventTypes, IJsonSchemaMetadataManager metadata, IExpandoObjectConverter converter, IEventTypeSchemaCache schemaCache)
{
    /// <summary>
    /// Releases personal data before constraint hashing.
    /// </summary>
    /// <param name="event">The stored event.</param>
    /// <param name="cancellationToken">The read deadline.</param>
    /// <returns>The released content and blanked paths, or the original content when no metadata applies.</returns>
    public async Task<(ExpandoObject Content, IReadOnlyList<string> BlankedPaths)> Release(AppendedEvent @event, CancellationToken cancellationToken = default)
    {
        var schema = await SchemaFor(@event, cancellationToken);
        if (schema?.HasSchemaMetadata() != true) return (@event.Content, []);
        var identifier = @event.Context.Subject.IsSet ? @event.Context.Subject.Value : @event.Context.EventSourceId.Value;
        var json = converter.ToJsonObject(@event.Content, schema);
        var (released, blanked) = await metadata.ReleaseReportingBlankedPaths(eventStore, @namespace, schema, identifier, json).WaitAsync(cancellationToken);
        return (converter.ToExpandoObject(released, schema), blanked);
    }

    /// <summary>
    /// Gets the top-level properties of a stored event that carry personal data according to its schema generation.
    /// </summary>
    /// <param name="event">The stored event.</param>
    /// <param name="cancellationToken">The read deadline.</param>
    /// <returns>The property names.</returns>
    public async Task<IReadOnlyCollection<string>> PersonalPropertiesOf(AppendedEvent @event, CancellationToken cancellationToken = default) =>
        await SchemaFor(@event, cancellationToken) is { } schema ? ConstraintPersonalData.PropertiesOf(schema) : [];

    /// <summary>
    /// Identifies blanked or empty inputs that cannot produce a claim.
    /// </summary>
    /// <param name="definition">The unique declaration.</param>
    /// <param name="context">The released event context.</param>
    /// <returns>Whether reindexing and replay should skip the claim.</returns>
    internal static bool CannotClaim(UniqueConstraintDefinition definition, ConstraintValidationContext context) =>
        definition.SupportsEventType(context.EventTypeId) && !definition.RemovedWith.Contains(context.EventTypeId) &&
        (ClaimWasBlanked(definition, context) || definition.GetPropertiesAndValues(context).Any(property => string.IsNullOrEmpty(property.Value)));

    /// <summary>
    /// Determines whether a claimed property was blanked when the content was released.
    /// </summary>
    /// <param name="definition">The unique declaration, which must cover the event type.</param>
    /// <param name="context">The released event context.</param>
    /// <returns>Whether any claimed property was blanked.</returns>
    internal static bool ClaimWasBlanked(UniqueConstraintDefinition definition, ConstraintValidationContext context) =>
        context.BlankedPaths.Count > 0 && definition.EventDefinitions
            .Single(item => item.EventTypeId == context.EventTypeId).Properties.Any(context.WasBlanked);

    async Task<JsonSchema?> SchemaFor(AppendedEvent @event, CancellationToken cancellationToken)
    {
        var type = @event.Context.EventType;
        var schema = await eventTypes.FindStoredSchemaFor(type).WaitAsync(cancellationToken);
        return schema is null ? null : await schemaCache.GetProtectionSchemaFor(eventStore, type.Id, type.Generation, schema);
    }
}
