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
    public Task<AppendedEvent[]> ReleaseStrict(
        IEnumerable<AppendedEvent> events,
        IDictionary<EventType, EventTypeSchema> eventTypeSchemas) => ReleaseBatch(events, eventTypeSchemas, ReleaseMode.Strict);

    /// <inheritdoc/>
    public Task<AppendedEvent> ReleaseHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        ReleaseHistory(@event, eventTypeSchemas, strict: false);

    /// <inheritdoc/>
    public Task<AppendedEvent> ReleaseHistoryStrict(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas) =>
        ReleaseHistory(@event, eventTypeSchemas, strict: true);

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
        ReleaseHistory(@event, eventTypeSchemas, strict: false, fillRecordedDefaults: true);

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

    async Task<AppendedEvent> ReleaseHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, bool strict, bool fillRecordedDefaults = false)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        if (@event.Context.EventType.Id == GlobalEventTypes.Redaction || (@event.GenerationalContent.Count == 0 && @event.OriginalContent.Length == 0 && !@event.Revisions.Any()))
        {
            return @event;
        }

        var hasSubject = @event.Context.Subject is not null;
        var generations = new Dictionary<int, JsonObject?>();
        var fillSchemas = new Dictionary<EventType, EventTypeSchema>();
        foreach (var (generation, content) in @event.GenerationalContent)
        {
            var eventType = new EventType(@event.Context.EventType.Id, (uint)generation);
            if (string.IsNullOrEmpty(content) || !eventTypeSchemas.TryGetValue(eventType, out var schema))
            {
                continue;
            }

            var effective = await GetEffectiveSchema(@event, eventType, schema.Schema);
            if (effective.HasSchemaMetadata())
            {
                if (!hasSubject)
                {
                    continue;
                }

                generations[generation] = await ReleaseHistoryContent(@event, effective, content, strict);
            }

            fillSchemas[eventType] = schema with { Schema = effective };
        }

        if (!hasSubject)
        {
            return _contentDefaults.FillGenerations(@event, fillSchemas);
        }

        var original = await ReleaseRecordedContent(EventTypeGeneration.First, @event.OriginalContent);
        var revisions = new List<(EventRevision Revision, JsonObject? Content)>();
        foreach (var revision in @event.Revisions)
        {
            revisions.Add((revision, await ReleaseRecordedContent(revision.EventTypeGeneration, revision.Content)));
        }

        // Serialize after protected values have settled, and revalidate again after filling before returning history.
        var released = await ReleaseKeys.Complete(() => @event with
        {
            GenerationalContent = @event.GenerationalContent.ToDictionary(item => item.Key, item => generations.GetValueOrDefault(item.Key)?.ToJsonString() ?? item.Value),
            OriginalContent = original?.ToJsonString() ?? @event.OriginalContent,
            Revisions = revisions.Select(item => item.Revision with { Content = item.Content?.ToJsonString() ?? item.Revision.Content }).ToArray()
        });
        if (fillSchemas.Count == 0)
        {
            return released;
        }

        var filled = fillRecordedDefaults
            ? _contentDefaults.FillJoinHistory(released, fillSchemas)
            : _contentDefaults.FillGenerations(released, fillSchemas);
        return await ReleaseKeys.Complete(() => filled);

        async Task<JsonObject?> ReleaseRecordedContent(EventTypeGeneration generation, string content)
        {
            var eventType = new EventType(@event.Context.EventType.Id, generation);
            if (string.IsNullOrEmpty(content) || !eventTypeSchemas.TryGetValue(eventType, out var schema))
            {
                return null;
            }

            var effective = await GetEffectiveSchema(@event, eventType, schema.Schema);
            if (fillRecordedDefaults)
            {
                fillSchemas[eventType] = schema with { Schema = effective };
            }

            return effective.HasSchemaMetadata() ? await ReleaseHistoryContent(@event, effective, content, strict) : null;
        }
    }

    async Task<AppendedEvent[]> ReleaseBatch(IEnumerable<AppendedEvent> events, IDictionary<EventType, EventTypeSchema> eventTypeSchemas, ReleaseMode mode)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var releasedEvents = new List<AppendedEvent>();
        foreach (var @event in events)
        {
            var released = mode == ReleaseMode.ReportErasure ? @event with { ErasedProperties = [] } : @event;
            if (eventTypeSchemas.TryGetValue(@event.Context.EventType, out var schema))
            {
                var effective = await GetEffectiveSchema(@event, @event.Context.EventType, schema.Schema);
                released = await ReleaseWithEffective(released, effective, mode);
            }

            releasedEvents.Add(await ReleaseHistory(released, eventTypeSchemas, mode == ReleaseMode.Strict));
        }

        return await ReleaseKeys.Complete(releasedEvents.ToArray);
    }

    async Task<JsonObject?> ReleaseHistoryContent(AppendedEvent @event, JsonSchema effective, string content, bool strict) =>
        TryReadObject(content, out var json) ? await ReleaseContent(@event, effective, json!, strict) : null;

    async Task<AppendedEvent> ReleaseReportingErasureAfterLookup(AppendedEvent @event, ValueTask<JsonSchema> lookup) =>
        await ReleaseReportingErasureWithEffective(@event, await lookup);

    Task<AppendedEvent> ReleaseReportingErasureWithEffective(AppendedEvent @event, JsonSchema effective) =>
        @event.Context.Subject is not null
            ? ReleaseReportingErasureResolved(@event, effective)
            : Task.FromResult(effective.HasSchemaMetadata() ? @event : _contentDefaults.Fill(@event, effective));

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

        var releasedEvent = @event with
        {
            Content = expandoObjectConverter.ToExpandoObject(released.Value, schema),
            ErasedProperties = released.ErasedPaths
        };
        var filled = _contentDefaults.Fill(releasedEvent, schema);
        return await ReleaseKeys.Complete(() => filled);
    }

    async Task<AppendedEvent> ReleaseAfterLookup(AppendedEvent @event, ValueTask<JsonSchema> lookup) =>
        await ReleaseWithEffective(@event, await lookup);

    Task<AppendedEvent> ReleaseWithEffective(AppendedEvent @event, JsonSchema effective, ReleaseMode mode = ReleaseMode.Lenient)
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
            : ReleaseResolved(@event, effective, mode == ReleaseMode.Strict);
    }

    async Task<AppendedEvent> ReleaseResolved(AppendedEvent @event, JsonSchema schema, bool strict)
    {
        using var releaseScope = ReleaseKeys.BeginScope();
        var contentAsJson = expandoObjectConverter.ToJsonObject(@event.Content, schema);
        var released = await ReleaseContent(@event, schema, contentAsJson, strict);

        var releasedContent = expandoObjectConverter.ToExpandoObject(released, schema);
        var filled = _contentDefaults.Fill(@event with { Content = releasedContent }, schema);
        return await ReleaseKeys.Complete(() => filled);
    }

    ValueTask<JsonSchema> GetEffectiveSchema(AppendedEvent @event, EventType eventType, JsonSchema schema) =>
        schemaCache.GetProtectionSchemaFor(@event.Context.EventStore, eventType.Id, eventType.Generation, schema);

    Task<JsonObject> ReleaseContent(AppendedEvent @event, JsonSchema schema, JsonObject content, bool strict) => strict
        ? complianceManager.ReleaseStrict(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content)
        : complianceManager.Release(@event.Context.EventStore, @event.Context.Namespace, schema, @event.Context.Subject.Value, content);
}
