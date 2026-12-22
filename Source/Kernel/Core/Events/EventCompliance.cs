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
public class EventCompliance(
    IJsonSchemaMetadataManager complianceManager,
    IExpandoObjectConverter expandoObjectConverter,
    IEventTypeSchemaCache schemaCache) : IEventCompliance
{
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
        var lookup = schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, @event.Context.EventType.Id, @event.Context.EventType.Generation, schema);
#pragma warning disable MA0042 // Result is only read after IsCompletedSuccessfully, so it never blocks
        return lookup.IsCompletedSuccessfully
            ? ReleaseWithEffective(@event, lookup.Result)
            : ReleaseAfterLookup(@event, lookup);
#pragma warning restore MA0042
    }

    /// <inheritdoc/>
    public async Task<AppendedEvent> ReleaseStrict(AppendedEvent @event, JsonSchema schema)
    {
        var effective = await schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, @event.Context.EventType.Id, @event.Context.EventType.Generation, schema);
        return await ReleaseWithEffective(@event, effective, strict: true);
    }

    /// <inheritdoc/>
    public Task<AppendedEvent> ReleaseReportingErasure(AppendedEvent @event, JsonSchema schema)
    {
        // Not async: a warm lookup completes synchronously and must not add a task on the delivery path.
        var lookup = schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, @event.Context.EventType.Id, @event.Context.EventType.Generation, schema);
#pragma warning disable MA0042 // Result is only read after IsCompletedSuccessfully, so it never blocks
        return lookup.IsCompletedSuccessfully
            ? ReleaseReportingErasureResolved(@event, lookup.Result)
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

    async Task<AppendedEvent> ReleaseHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, ReleaseMode mode)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var omitErased = mode is ReleaseMode.PublicRead or ReleaseMode.ReportErasure;
        var hasRevisionHistory = @event.IsRevised || @event.OriginalContent.Length != 0;
        var erased = omitErased && @event.ErasedProperties.Count != 0;
        if (@event.Context.EventType.Id == GlobalEventTypes.Redaction || (erased && hasRevisionHistory))
        {
            return omitErased ? WithoutHistory(@event) : @event;
        }

        if (@event.Context.Subject is null || (@event.GenerationalContent.Count == 0 && @event.OriginalContent.Length == 0 && !@event.Revisions.Any()))
        {
            return erased ? WithoutHashes(@event) : @event;
        }

        var fenceUnavailable = false;
        async Task<(JsonObject? Content, bool Verified)> ReleaseVersion(EventTypeGeneration generation, string content)
        {
            var type = new EventType(@event.Context.EventType.Id, generation);
            try
            {
                var (released, hasErasedProperties, verified) = await ReleaseHistoryContent(@event, type, content, eventTypeSchemas, mode);
                erased |= hasErasedProperties;
                return (released, verified);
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
            generations[generation] = await ReleaseVersion((uint)generation, content);
        }

        var (original, _) = await ReleaseVersion(EventTypeGeneration.First, @event.OriginalContent);
        var revisions = new List<(EventRevision Revision, JsonObject? Content)>();
        foreach (var revision in @event.Revisions)
        {
            var (content, _) = await ReleaseVersion(revision.EventTypeGeneration, revision.Content);
            revisions.Add((revision, content));
        }

        // Unrevised generation variants are needed for exact-generation decision reads. Keep them
        // after erasure only if they went through the applicable protection schema.
        return await ReleaseKeys.Complete(() => fenceUnavailable || (erased && hasRevisionHistory)
            ? WithoutHistory(@event)
            : (erased ? WithoutHashes(@event) : @event) with
            {
                GenerationalContent = @event.GenerationalContent
                    .Where(item => !erased || generations[item.Key].Verified)
                    .ToDictionary(item => item.Key, item => generations[item.Key].Content?.ToJsonString() ?? item.Value),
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
            var released = mode is ReleaseMode.PublicRead or ReleaseMode.ReportErasure ? @event with { ErasedProperties = [] } : @event;
            if (eventTypeSchemas.TryGetValue(@event.Context.EventType, out var schema) && @event.Context.Subject is not null)
            {
                var effective = await schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, @event.Context.EventType.Id, @event.Context.EventType.Generation, schema.Schema);
                if (effective.HasSchemaMetadata())
                {
                    released = await ReleaseCurrentForBatch(@event, effective, mode);
                }
            }

            var result = await ReleaseHistory(released, eventTypeSchemas, mode);
            releasedEvents.Add(mode == ReleaseMode.PublicRead ? result with { ErasedProperties = @event.ErasedProperties } : result);
        }

        return await ReleaseKeys.Complete(releasedEvents.ToArray);
    }

    async Task<AppendedEvent> ReleaseCurrentForBatch(AppendedEvent @event, JsonSchema schema, ReleaseMode mode)
    {
        if (mode is ReleaseMode.Lenient or ReleaseMode.Strict)
        {
            return await ReleaseResolved(@event, schema, strict: mode == ReleaseMode.Strict);
        }

        try
        {
            return await ReleaseReportingErasureResolved(@event, schema);
        }
        catch (EncryptionKeyFenceUnavailable) when (mode == ReleaseMode.PublicRead)
        {
            return WithoutHistory(await ReleaseResolved(@event, schema, strict: false));
        }
    }

    async Task<(JsonObject? Content, bool IsErased, bool Verified)> ReleaseHistoryContent(AppendedEvent @event, EventType eventType, string content, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, ReleaseMode mode)
    {
        if (string.IsNullOrEmpty(content) || !eventTypeSchemas.TryGetValue(eventType, out var schema))
        {
            return (null, false, false);
        }

        var effective = await schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, eventType.Id, eventType.Generation, schema.Schema);
        if (!TryReadObject(content, out var json))
        {
            return (null, false, false);
        }

        if (!effective.HasSchemaMetadata())
        {
            return (null, false, true);
        }

        if (mode is ReleaseMode.PublicRead or ReleaseMode.ReportErasure)
        {
            var released = await ReleaseContentReportingErasure(@event, effective, json!);
            return (released.Value, released.ErasedPaths.Count != 0, true);
        }

        return (await ReleaseContent(@event, effective, json!, mode == ReleaseMode.Strict), false, true);
    }

    async Task<AppendedEvent> ReleaseReportingErasureAfterLookup(AppendedEvent @event, ValueTask<JsonSchema> lookup) =>
        await ReleaseReportingErasureResolved(@event, await lookup);

    async Task<AppendedEvent> ReleaseReportingErasureResolved(AppendedEvent @event, JsonSchema schema)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var contentAsJson = expandoObjectConverter.ToJsonObject(@event.Content, schema);
        var released = await ReleaseContentReportingErasure(@event, schema, contentAsJson);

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

    Task<(JsonObject Value, IReadOnlyList<string> ErasedPaths)> ReleaseContentReportingErasure(AppendedEvent @event, JsonSchema schema, JsonObject content) =>
        complianceManager.ReleaseReportingErasedProperties(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content);

    Task<JsonObject> ReleaseContent(AppendedEvent @event, JsonSchema schema, JsonObject content, bool strict) => strict
        ? complianceManager.ReleaseStrict(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content)
        : complianceManager.Release(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content);
}
