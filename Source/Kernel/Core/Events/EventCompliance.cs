// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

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
        ReportErasure = 2,
        PublicRead = 3
    }

    /// <inheritdoc/>
    public Task<AppendedEvent> Release(AppendedEvent @event, JsonSchema schema)
    {
        // Not async: a warm lookup completes synchronously and must not add a task on the delivery path.
        var lookup = GetEffectiveSchema(@event, @event.Context.EventType, schema);
#pragma warning disable MA0042 // Result is only read after IsCompletedSuccessfully, so it never blocks
        return lookup.IsCompletedSuccessfully
            ? ReleaseWithEffective(@event, lookup.Result)
            : ReleaseAfterLookup(@event, lookup);
#pragma warning restore MA0042
    }

    /// <inheritdoc/>
    public async Task<AppendedEvent> ReleaseStrict(AppendedEvent @event, JsonSchema schema)
    {
        var effective = await GetEffectiveSchema(@event, @event.Context.EventType, schema);
        return await ReleaseWithEffective(@event, effective, ReleaseMode.Strict);
    }

    /// <inheritdoc/>
    public Task<AppendedEvent> ReleaseReportingErasure(AppendedEvent @event, JsonSchema schema)
    {
        // Not async: a warm lookup completes synchronously and must not add a task on the delivery path.
        var lookup = GetEffectiveSchema(@event, @event.Context.EventType, schema);
#pragma warning disable MA0042 // Result is only read after IsCompletedSuccessfully, so it never blocks
        return lookup.IsCompletedSuccessfully
            ? ReleaseReportingErasureWithEffective(@event, lookup.Result)
            : ReleaseReportingErasureAfterLookup(@event, lookup);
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
    public Task<AppendedEvent[]> ReleaseForPublicRead(
        IEnumerable<AppendedEvent> events,
        IDictionary<EventType, EventTypeSchema> eventTypeSchemas) => ReleaseBatch(events, eventTypeSchemas, ReleaseMode.PublicRead);

    Task<AppendedEvent[]> IEventCompliance.ReleaseForClientRead(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> schemas, bool reportErasure) =>
        ReleaseForClientRead(events, schemas, reportErasure);

    Task<AppendedEvent[]> IEventCompliance.ReleaseForExternalObserver(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> schemas) =>
        ReleaseForExternalObserver(events, schemas);

    Task<AppendedEvent> IEventCompliance.ReleaseCurrentForExternalObserver(AppendedEvent @event, JsonSchema schema) =>
        ReleaseCurrentForExternalObserver(@event, schema);

    Task<AppendedEvent> IEventCompliance.ReleaseHistoryForExternalObserver(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> schemas) =>
        ReleaseHistoryForExternalObserver(@event, schemas);

    /// <inheritdoc/>
    public Task<AppendedEvent[]> ReleaseStrict(
        IEnumerable<AppendedEvent> events,
        IDictionary<EventType, EventTypeSchema> eventTypeSchemas) => ReleaseBatch(events, eventTypeSchemas, ReleaseMode.Strict);

    /// <inheritdoc/>
    public Task<AppendedEvent> ReleaseHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        ReleaseHistory(@event, eventTypeSchemas, ReleaseMode.Lenient);

    /// <inheritdoc/>
    public Task<AppendedEvent> ReleaseHistoryStrict(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        ReleaseHistory(@event, eventTypeSchemas, ReleaseMode.Strict);

    Task<AppendedEvent> IEventCompliance.ReleaseJoinHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        ReleaseJoinHistory(@event, eventTypeSchemas);

    /// <summary>
    /// Runs a strict release without exposing sensitive failure details to partition diagnostics.
    /// </summary>
    /// <param name="release">The strict release operation.</param>
    /// <returns>The released events.</returns>
    /// <exception cref="InvalidOperationException">Protected values could not be released.</exception>
    /// <exception cref="TimeoutException">The release timed out; the original message and causes are not kept.</exception>
    /// <exception cref="OperationCanceledException">The release was cancelled; only the cancellation token is kept.</exception>
    internal static async Task<AppendedEvent[]> ReleaseForForwarding(Func<Task<AppendedEvent[]>> release)
    {
        try
        {
            return await release();
        }
        catch (TimeoutException)
        {
            // Kept a timeout so it is still recorded as one, but without the original message or causes.
            throw new TimeoutException("Protected event release timed out");
        }
        catch (OperationCanceledException cancelled)
        {
            // A cancellation caused by a timeout (an HTTP request timeout) must still be classified as a timeout.
            var timeout = cancelled.ToFailureKind() == FailureKind.Timeout ? new TimeoutException("Protected event release timed out") : null;
            throw new OperationCanceledException("Protected event release was cancelled", timeout, cancelled.CancellationToken);
        }
        catch (Exception exception) when (exception is not (PinnedEventTypeGenerationUnavailable or EventTypeGenerationNotRegisteredForObserver))
        {
            // Failed partitions and delivery logs must not retain release messages or inner exceptions containing PII.
            throw new InvalidOperationException($"Protected event release failed: {DescribeCauses(exception)}");
        }
    }

    /// <inheritdoc cref="IEventCompliance.ReleaseJoinHistory"/>
    protected Task<AppendedEvent> ReleaseJoinHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        ReleaseHistory(@event, eventTypeSchemas, ReleaseMode.Lenient, fillRecordedDefaults: true);

    /// <inheritdoc cref="IEventCompliance.ReleaseForClientRead"/>
    protected Task<AppendedEvent[]> ReleaseForClientRead(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> schemas, bool reportErasure) =>
        ReleaseBatch(events, schemas, reportErasure ? ReleaseMode.ReportErasure : ReleaseMode.PublicRead, normalizeForClient: true);

    /// <inheritdoc cref="IEventCompliance.ReleaseForExternalObserver"/>
    protected Task<AppendedEvent[]> ReleaseForExternalObserver(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> schemas) =>
        ReleaseBatch(events, schemas, ReleaseMode.Lenient, normalizeForClient: true);

    /// <inheritdoc cref="IEventCompliance.ReleaseCurrentForExternalObserver"/>
    protected async Task<AppendedEvent> ReleaseCurrentForExternalObserver(AppendedEvent @event, JsonSchema schema)
    {
        var effective = await GetEffectiveSchema(@event, @event.Context.EventType, schema);
        return await ReleaseWithEffective(@event, effective, normalizeForClient: true);
    }

    /// <inheritdoc cref="IEventCompliance.ReleaseHistoryForExternalObserver"/>
    protected Task<AppendedEvent> ReleaseHistoryForExternalObserver(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> schemas) =>
        ReleaseHistory(@event, schemas, ReleaseMode.Lenient, normalizeForClient: true);

    /// <summary>
    /// Describes an exception and its causes by type only, so no message reaches diagnostics.
    /// </summary>
    /// <param name="exception">The exception to describe.</param>
    /// <returns>The cause types, outermost first; every cause of an <see cref="AggregateException"/> is listed in brackets.</returns>
    static string DescribeCauses(Exception exception)
    {
        var name = exception.GetType().Name;
        if (exception is AggregateException aggregate)
        {
            return $"{name} [{string.Join(", ", aggregate.InnerExceptions.Select(DescribeCauses))}]";
        }

        return exception.InnerException is { } inner ? $"{name} -> {DescribeCauses(inner)}" : name;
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

    static AppendedEvent WithoutHashes(AppendedEvent @event) => @event with
    {
        Context = @event.Context with { Hash = EventHash.NotSet },
        GenerationalHashes = new Dictionary<int, EventHash>()
    };

    static AppendedEvent WithoutHistory(AppendedEvent @event) => WithoutHashes(@event) with
    {
        GenerationalContent = new Dictionary<int, string>(),
        OriginalContent = string.Empty,
        Revisions = [],
        RevisedGeneration = null,
        HistoryWithheld = true
    };

    async Task<AppendedEvent> ReleaseHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, ReleaseMode mode, bool fillRecordedDefaults = false, bool normalizeForClient = false)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var omitErased = mode is ReleaseMode.PublicRead or ReleaseMode.ReportErasure;
        var hasRevisionHistory = @event.IsRevised || @event.OriginalContent.Length != 0;
        var erased = omitErased && @event.ErasedProperties.Count != 0;
        if (@event.Context.EventType.Id == GlobalEventTypes.Redaction || (erased && hasRevisionHistory))
        {
            return omitErased ? WithoutHistory(@event) : @event;
        }

        if (@event.GenerationalContent.Count == 0 && @event.OriginalContent.Length == 0 && !@event.Revisions.Any())
        {
            return erased ? WithoutHashes(@event) : @event;
        }

        if (@event.Context.Subject is null)
        {
            var unprotected = await FillUnprotectedGenerations(@event, eventTypeSchemas);
            return erased ? WithoutHashes(unprotected) : unprotected;
        }

        var fenceUnavailable = false;
        var fillSchemas = new Dictionary<EventType, EventTypeSchema>();
        async Task<(JsonObject? Content, bool Verified)> ReleaseVersion(EventTypeGeneration generation, string content, bool fillDefaults)
        {
            var type = new EventType(@event.Context.EventType.Id, generation);
            try
            {
                var (released, hasErasedProperties, verified, effective) = await ReleaseHistoryContent(@event, type, content, eventTypeSchemas, mode);
                erased |= hasErasedProperties;
                if (fillDefaults && effective is not null)
                {
                    fillSchemas[type] = effective;
                }

                return (normalizeForClient && released is not null && effective is not null ? ReleasedClientValues.Normalize(released, effective.Schema) : released, verified);
            }
            catch (EncryptionKeyFenceUnavailable) when (mode == ReleaseMode.PublicRead)
            {
                // An ordinary read may still return current content, but cannot show history.
                fenceUnavailable = true;
                return (null, false);
            }
        }

        var generations = new Dictionary<int, (JsonObject? Content, bool Verified)>();
        foreach (var (generation, content) in @event.GenerationalContent)
        {
            generations[generation] = await ReleaseVersion((uint)generation, content, fillDefaults: true);
        }

        var (original, _) = await ReleaseVersion(EventTypeGeneration.First, @event.OriginalContent, fillRecordedDefaults);
        var revisions = new List<(EventRevision Revision, JsonObject? Content)>();
        foreach (var revision in @event.Revisions)
        {
            var (content, _) = await ReleaseVersion(revision.EventTypeGeneration, revision.Content, fillRecordedDefaults);
            revisions.Add((revision, content));
        }

        // Unrevised generation variants are needed for exact-generation decision reads. Keep them
        // after erasure only if they went through the applicable protection schema.
        var result = await ReleaseKeys.Complete(() => fenceUnavailable || (erased && hasRevisionHistory)
            ? WithoutHistory(@event)
            : (erased ? WithoutHashes(@event) : @event) with
            {
                GenerationalContent = @event.GenerationalContent
                    .Where(item => !erased || generations[item.Key].Verified)
                    .ToDictionary(item => item.Key, item => generations[item.Key].Content?.ToJsonString() ?? item.Value),
                OriginalContent = original?.ToJsonString() ?? @event.OriginalContent,
                Revisions = revisions.Select(item => item.Revision with { Content = item.Content?.ToJsonString() ?? item.Revision.Content }).ToArray()
            });
        if (result.HistoryWithheld || fillSchemas.Count == 0)
        {
            return result;
        }

        // Fill only what was released and kept, and revalidate the keys again after filling.
        var filled = fillRecordedDefaults
            ? _contentDefaults.FillJoinHistory(result, fillSchemas)
            : _contentDefaults.FillGenerations(result, fillSchemas);
        return await ReleaseKeys.Complete(() => filled);
    }

    async Task<AppendedEvent> FillUnprotectedGenerations(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas)
    {
        // Protected content cannot be released without a subject, so its generation is left as stored.
        var fillSchemas = new Dictionary<EventType, EventTypeSchema>();
        foreach (var generation in @event.GenerationalContent.Keys)
        {
            var type = new EventType(@event.Context.EventType.Id, (uint)generation);
            if (eventTypeSchemas.TryGetValue(type, out var schema) && await GetEffectiveSchema(@event, type, schema.Schema) is var effective && !effective.HasSchemaMetadata())
            {
                fillSchemas[type] = schema with { Schema = effective };
            }
        }

        return _contentDefaults.FillGenerations(@event, fillSchemas);
    }

    async Task<AppendedEvent[]> ReleaseBatch(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, ReleaseMode mode, bool normalizeForClient = false)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var releasedEvents = new List<AppendedEvent>();
        foreach (var @event in events)
        {
            var released = mode is ReleaseMode.PublicRead or ReleaseMode.ReportErasure ? @event with { ErasedProperties = [] } : @event;
            JsonSchema? clientSchema = null;
            if (eventTypeSchemas.TryGetValue(@event.Context.EventType, out var schema))
            {
                var effective = await GetEffectiveSchema(@event, @event.Context.EventType, schema.Schema);
                if (!effective.HasSchemaMetadata())
                {
                    released = _contentDefaults.Fill(released, effective);
                }
                else if (@event.Context.Subject is not null)
                {
                    released = await ReleaseCurrentForBatch(@event, effective, mode, normalizeForClient);
                    clientSchema = effective;
                }
            }

            var result = await ReleaseHistory(released, eventTypeSchemas, mode, normalizeForClient: normalizeForClient);
            if (normalizeForClient && clientSchema is not null)
            {
                result = result with { Content = ReleasedClientValues.Normalize(result.Content, clientSchema) };
            }
            releasedEvents.Add(mode == ReleaseMode.PublicRead ? result with { ErasedProperties = @event.ErasedProperties } : result);
        }

        return await ReleaseKeys.Complete(releasedEvents.ToArray);
    }

    async Task<AppendedEvent> ReleaseCurrentForBatch(AppendedEvent @event, JsonSchema schema, ReleaseMode mode, bool normalizeForClient)
    {
        if (mode is ReleaseMode.Lenient or ReleaseMode.Strict)
        {
            return await ReleaseResolved(@event, schema, strict: mode == ReleaseMode.Strict, normalizeForClient: normalizeForClient);
        }

        try
        {
            return await ReleaseReportingErasureResolved(@event, schema, normalizeForClient);
        }
        catch (EncryptionKeyFenceUnavailable) when (mode == ReleaseMode.PublicRead)
        {
            return WithoutHistory(await ReleaseResolved(@event, schema, strict: false, normalizeForClient: normalizeForClient));
        }
    }

    async Task<(JsonObject? Content, bool IsErased, bool Verified, EventTypeSchema? EffectiveSchema)> ReleaseHistoryContent(AppendedEvent @event, EventType eventType, string content, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, ReleaseMode mode)
    {
        if (string.IsNullOrEmpty(content) || !eventTypeSchemas.TryGetValue(eventType, out var schema))
        {
            return (null, false, false, null);
        }

        var effective = await GetEffectiveSchema(@event, eventType, schema.Schema);
        if (!TryReadObject(content, out var json))
        {
            return (null, false, false, null);
        }

        if (!effective.HasSchemaMetadata())
        {
            return (null, false, true, schema with { Schema = effective });
        }

        if (mode is ReleaseMode.PublicRead or ReleaseMode.ReportErasure)
        {
            var released = await ReleaseContentReportingErasure(@event, effective, json!);
            return (released.Value, released.ErasedPaths.Count != 0, true, schema with { Schema = effective });
        }

        return (await ReleaseContent(@event, effective, json!, mode == ReleaseMode.Strict), false, true, schema with { Schema = effective });
    }

    async Task<AppendedEvent> ReleaseReportingErasureAfterLookup(AppendedEvent @event, ValueTask<JsonSchema> lookup) =>
        await ReleaseReportingErasureWithEffective(@event, await lookup);

    Task<AppendedEvent> ReleaseReportingErasureWithEffective(AppendedEvent @event, JsonSchema effective)
    {
        if (StoredFutureReleaseScope.IsActive && effective.HasSchemaMetadata() && @event.Context.Subject?.IsSet != true)
        {
            throw new InvalidOperationException("The protected event has no compliance subject.");
        }

        return @event.Context.Subject is not null
            ? ReleaseReportingErasureResolved(@event, effective)
            : Task.FromResult(effective.HasSchemaMetadata() ? @event : _contentDefaults.Fill(@event, effective));
    }

    async Task<AppendedEvent> ReleaseReportingErasureResolved(AppendedEvent @event, JsonSchema schema, bool normalizeForClient = false)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var contentAsJson = expandoObjectConverter.ToJsonObject(@event.Content, schema);
        var released = await ReleaseContentReportingErasure(@event, schema, contentAsJson);

        var releasedEvent = @event with
        {
            Content = normalizeForClient
                ? ReleasedClientValues.ToClientContent(released.Value, schema, expandoObjectConverter)
                : expandoObjectConverter.ToExpandoObject(released.Value, schema),
            ErasedProperties = released.ErasedPaths
        };
        var filled = _contentDefaults.Fill(releasedEvent, schema);
        return await ReleaseKeys.Complete(() => filled);
    }

    async Task<AppendedEvent> ReleaseAfterLookup(AppendedEvent @event, ValueTask<JsonSchema> lookup) =>
        await ReleaseWithEffective(@event, await lookup);

    Task<AppendedEvent> ReleaseWithEffective(AppendedEvent @event, JsonSchema effective, ReleaseMode mode = ReleaseMode.Lenient, bool normalizeForClient = false)
    {
        if (!effective.HasSchemaMetadata())
        {
            return Task.FromResult(_contentDefaults.Fill(@event, effective));
        }

        if (@event.Context.Subject is null)
        {
            return Task.FromResult(@event);
        }

        return mode == ReleaseMode.ReportErasure
            ? ReleaseReportingErasureResolved(@event, effective)
            : ReleaseResolved(@event, effective, mode == ReleaseMode.Strict, normalizeForClient);
    }

    async Task<AppendedEvent> ReleaseResolved(AppendedEvent @event, JsonSchema schema, bool strict, bool normalizeForClient = false)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var contentAsJson = expandoObjectConverter.ToJsonObject(@event.Content, schema);
        var released = await ReleaseContent(@event, schema, contentAsJson, strict);

        var releasedContent = normalizeForClient
            ? ReleasedClientValues.ToClientContent(released, schema, expandoObjectConverter)
            : expandoObjectConverter.ToExpandoObject(released, schema);
        var filled = _contentDefaults.Fill(@event with { Content = releasedContent }, schema);
        return await ReleaseKeys.Complete(() => filled);
    }

    Task<(JsonObject Value, IReadOnlyList<string> ErasedPaths)> ReleaseContentReportingErasure(AppendedEvent @event, JsonSchema schema, JsonObject content) =>
        complianceManager.ReleaseReportingErasedProperties(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content);

    ValueTask<JsonSchema> GetEffectiveSchema(AppendedEvent @event, EventType eventType, JsonSchema schema) =>
        schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, eventType.Id, eventType.Generation, schema);

    Task<JsonObject> ReleaseContent(AppendedEvent @event, JsonSchema schema, JsonObject content, bool strict) => strict
        ? complianceManager.ReleaseStrict(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content)
        : complianceManager.Release(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content);
}
