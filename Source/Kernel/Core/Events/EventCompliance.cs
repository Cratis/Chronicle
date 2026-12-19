// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Represents an implementation of <see cref="IEventCompliance"/> for applying compliance release to event content.
/// </summary>
/// <param name="complianceManager">The <see cref="IJsonSchemaMetadataManager"/> to use for releasing compliance.</param>
/// <param name="expandoObjectConverter">The <see cref="IExpandoObjectConverter"/> for converting event content.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
/// <param name="contentDefaults">The <see cref="IEventContentDefaults"/> that fills absent properties from the defaults their generation records.</param>
public class EventCompliance(
    IJsonSchemaMetadataManager complianceManager,
    IExpandoObjectConverter expandoObjectConverter,
    IEventTypeSchemaCache schemaCache,
    IEventContentDefaults? contentDefaults = null) : IEventCompliance
{
    readonly IEventContentDefaults _contentDefaults = contentDefaults ?? new EventContentDefaults(new TypeFormats());

    enum ReleaseMode
    {
        Lenient = 0,
        Strict = 1,
        ReportErasure = 2
    }

    /// <inheritdoc/>
    public Task<AppendedEvent> Release(AppendedEvent @event, JsonSchema schema)
    {
        // Not async: a warm lookup completes synchronously and must not add a task on the delivery path.
        var lookup = schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, @event.Context.EventType.Id, @event.Context.EventType.Generation, schema);
#pragma warning disable MA0042 // Result is only read after IsCompletedSuccessfully, so it never blocks
        return Filled(
            lookup.IsCompletedSuccessfully
                ? ReleaseWithEffective(@event, lookup.Result)
                : ReleaseAfterLookup(@event, lookup),
            schema);
#pragma warning restore MA0042
    }

    /// <inheritdoc/>
    public async Task<AppendedEvent> ReleaseStrict(AppendedEvent @event, JsonSchema schema)
    {
        var effective = await schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, @event.Context.EventType.Id, @event.Context.EventType.Generation, schema);
        return _contentDefaults.Fill(await ReleaseWithEffective(@event, effective, strict: true), schema);
    }

    /// <inheritdoc/>
    public Task<AppendedEvent> ReleaseReportingErasure(AppendedEvent @event, JsonSchema schema)
    {
        // Not async: a warm lookup completes synchronously and must not add a task on the delivery path.
        var lookup = schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, @event.Context.EventType.Id, @event.Context.EventType.Generation, schema);
#pragma warning disable MA0042 // Result is only read after IsCompletedSuccessfully, so it never blocks
        return Filled(
            lookup.IsCompletedSuccessfully
                ? ReleaseReportingErasureResolved(@event, lookup.Result)
                : ReleaseReportingErasureAfterLookup(@event, lookup),
            schema);
#pragma warning restore MA0042
    }

    /// <inheritdoc/>
    public Task<AppendedEvent[]> ReleaseReportingErasure(
        IEnumerable<AppendedEvent> events,
        IDictionary<EventType, EventTypeSchema> eventTypeSchemas) => ReleaseBatch(events, eventTypeSchemas, ReleaseMode.ReportErasure);

    /// <inheritdoc/>
    public Task<AppendedEvent[]> Release(
        IEnumerable<AppendedEvent> events,
        IDictionary<EventType, EventTypeSchema> eventTypeSchemas) => ReleaseBatch(events, eventTypeSchemas, ReleaseMode.Lenient);

    /// <inheritdoc/>
    public Task<AppendedEvent[]> ReleaseStrict(
        IEnumerable<AppendedEvent> events,
        IDictionary<EventType, EventTypeSchema> eventTypeSchemas) => ReleaseBatch(events, eventTypeSchemas, ReleaseMode.Strict);

    /// <inheritdoc/>
    public async Task<AppendedEvent> ReleaseHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        _contentDefaults.FillGenerations(await ReleaseHistory(@event, eventTypeSchemas, strict: false), eventTypeSchemas);

    /// <inheritdoc/>
    public async Task<AppendedEvent> ReleaseHistoryStrict(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        _contentDefaults.FillGenerations(await ReleaseHistory(@event, eventTypeSchemas, strict: true), eventTypeSchemas);

    /// <summary>
    /// Runs a strict release without exposing sensitive failure details to partition diagnostics.
    /// </summary>
    /// <param name="release">The strict release operation.</param>
    /// <returns>The released events.</returns>
    /// <exception cref="InvalidOperationException">Protected values could not be released.</exception>
    internal static async Task<AppendedEvent[]> ReleaseForForwarding(Func<Task<AppendedEvent[]>> release)
    {
        try
        {
            return await release();
        }
        catch (Exception exception) when (exception is not (PinnedEventTypeGenerationUnavailable or EventTypeGenerationNotRegisteredForObserver or TimeoutException or OperationCanceledException))
        {
            // Failed partitions and delivery logs must not retain release messages or inner exceptions containing PII.
            var types = new List<string>();
            for (var cause = exception; cause is not null; cause = cause.InnerException)
            {
                types.Add(cause.GetType().Name);
            }
            throw new InvalidOperationException($"Protected event release failed: {string.Join(" -> ", types)}");
        }
    }

    static bool TryReadObject(string content, out JsonObject? json)
    {
        try
        {
            json = JsonNode.Parse(content) as JsonObject;
            return json is not null;
        }
        catch (JsonException)
        {
            json = null;
            return false;
        }
    }

    async Task<AppendedEvent> ReleaseHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, bool strict)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        if (@event.Context.EventType.Id == GlobalEventTypes.Redaction || @event.Context.Subject is null || (@event.GenerationalContent.Count == 0 && @event.OriginalContent.Length == 0 && !@event.Revisions.Any()))
        {
            return @event;
        }

        var generations = new Dictionary<int, JsonObject?>();
        foreach (var (generation, content) in @event.GenerationalContent)
        {
            generations[generation] = await ReleaseHistoryContent(@event, new(@event.Context.EventType.Id, (uint)generation), content, eventTypeSchemas, strict);
        }

        var original = await ReleaseHistoryContent(@event, new(@event.Context.EventType.Id, EventTypeGeneration.First), @event.OriginalContent, eventTypeSchemas, strict);
        var revisions = new List<(EventRevision Revision, JsonObject? Content)>();
        foreach (var revision in @event.Revisions)
        {
            revisions.Add((revision, await ReleaseHistoryContent(@event, new(@event.Context.EventType.Id, revision.EventTypeGeneration), revision.Content, eventTypeSchemas, strict)));
        }

        // Serialize only at the lease-validated hand-off, after protected values have settled.
        return await ReleaseKeys.Complete(() => @event with
        {
            GenerationalContent = @event.GenerationalContent.ToDictionary(item => item.Key, item => generations[item.Key]?.ToJsonString() ?? item.Value),
            OriginalContent = original?.ToJsonString() ?? @event.OriginalContent,
            Revisions = revisions.Select(item => item.Revision with { Content = item.Content?.ToJsonString() ?? item.Revision.Content }).ToArray()
        });
    }

    async Task<AppendedEvent[]> ReleaseBatch(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, ReleaseMode mode)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var releasedEvents = new List<AppendedEvent>();
        foreach (var @event in events)
        {
            var released = mode == ReleaseMode.ReportErasure ? @event with { ErasedProperties = [] } : @event;
            if (eventTypeSchemas.TryGetValue(@event.Context.EventType, out var schema) && @event.Context.Subject is not null)
            {
                var effective = await schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, @event.Context.EventType.Id, @event.Context.EventType.Generation, schema.Schema);
                if (effective.HasSchemaMetadata())
                {
                    released = mode == ReleaseMode.ReportErasure
                        ? await ReleaseReportingErasureResolved(@event, effective)
                        : await ReleaseResolved(@event, effective, mode == ReleaseMode.Strict);
                }
            }

            if (schema is not null)
            {
                released = _contentDefaults.Fill(released, schema.Schema);
            }

            releasedEvents.Add(_contentDefaults.FillGenerations(await ReleaseHistory(released, eventTypeSchemas, mode == ReleaseMode.Strict), eventTypeSchemas));
        }

        return await ReleaseKeys.Complete(releasedEvents.ToArray);
    }

    async Task<JsonObject?> ReleaseHistoryContent(AppendedEvent @event, EventType eventType, string content, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, bool strict)
    {
        if (string.IsNullOrEmpty(content) || !eventTypeSchemas.TryGetValue(eventType, out var schema))
        {
            return null;
        }

        var effective = await schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, eventType.Id, eventType.Generation, schema.Schema);
        if (!effective.HasSchemaMetadata() || !TryReadObject(content, out var json))
        {
            return null;
        }

        return await ReleaseContent(@event, effective, json!, strict);
    }

    async Task<AppendedEvent> FillAfterRelease(Task<AppendedEvent> released, JsonSchema schema) =>
        _contentDefaults.Fill(await released, schema);

    Task<AppendedEvent> Filled(Task<AppendedEvent> released, JsonSchema schema)
    {
        // Not async: an event with nothing to fill keeps the very task it was released with.
        if (!released.IsCompletedSuccessfully)
        {
            return FillAfterRelease(released, schema);
        }

#pragma warning disable MA0042, CA1849 // Result is only read after IsCompletedSuccessfully, so it never blocks
        var filled = _contentDefaults.Fill(released.Result, schema);
        return ReferenceEquals(filled, released.Result) ? released : Task.FromResult(filled);
#pragma warning restore MA0042, CA1849
    }

    async Task<AppendedEvent> ReleaseReportingErasureAfterLookup(AppendedEvent @event, ValueTask<JsonSchema> lookup) =>
        await ReleaseReportingErasureResolved(@event, await lookup);

    async Task<AppendedEvent> ReleaseReportingErasureResolved(AppendedEvent @event, JsonSchema schema)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var contentAsJson = expandoObjectConverter.ToJsonObject(@event.Content, schema);
        var released = await complianceManager.ReleaseReportingErasedProperties(
            @event.Context.EventStore,
            @event.Context.Namespace,
            schema,
            @event.Context.Subject.Value,
            contentAsJson);

        return await ReleaseKeys.Complete(() => @event with
        {
            Content = expandoObjectConverter.ToExpandoObject(released.Value, schema),
            ErasedProperties = released.ErasedPaths
        });
    }

    async Task<AppendedEvent> ReleaseAfterLookup(AppendedEvent @event, ValueTask<JsonSchema> lookup) =>
        await ReleaseWithEffective(@event, await lookup);

    Task<AppendedEvent> ReleaseWithEffective(AppendedEvent @event, JsonSchema effective, bool strict = false)
    {
        // Same rule as the batch overload: content without effective protection is returned untouched.
        return effective.HasSchemaMetadata() ? ReleaseResolved(@event, effective, strict) : Task.FromResult(@event);
    }

    async Task<AppendedEvent> ReleaseResolved(AppendedEvent @event, JsonSchema schema, bool strict)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var contentAsJson = expandoObjectConverter.ToJsonObject(@event.Content, schema);
        var released = await ReleaseContent(@event, schema, contentAsJson, strict);

        var releasedContent = expandoObjectConverter.ToExpandoObject(released, schema);
        return await ReleaseKeys.Complete(() => @event with { Content = releasedContent });
    }

    Task<JsonObject> ReleaseContent(AppendedEvent @event, JsonSchema schema, JsonObject content, bool strict) => strict
        ? complianceManager.ReleaseStrict(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content)
        : complianceManager.Release(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content);
}
