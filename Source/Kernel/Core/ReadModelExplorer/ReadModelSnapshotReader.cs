// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Sequences;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using AppendedEvent = Cratis.Chronicle.Concepts.Events.AppendedEvent;
using EventType = Cratis.Chronicle.Concepts.Events.EventType;

namespace Cratis.Chronicle.ReadModelExplorer;

/// <summary>
/// Reads the snapshots a read model instance passed through, by replaying the events behind it.
/// </summary>
internal static class ReadModelSnapshotReader
{
    /// <summary>
    /// Folds an instance's events into snapshots, grouped the way the caller asked for.
    /// </summary>
    /// <param name="readModelIdentifier">The read model to read snapshots of.</param>
    /// <param name="eventStore">The event store the read model lives in.</param>
    /// <param name="namespace">The namespace the read model lives in.</param>
    /// <param name="eventSequenceId">The event sequence to read from.</param>
    /// <param name="readModelKey">The key of the instance to fold.</param>
    /// <param name="grouping">How to group the events into snapshots.</param>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to resolve the read model and its projection with.</param>
    /// <param name="storage">The <see cref="IStorage"/> to read events and definitions from.</param>
    /// <param name="eventCompliance">The <see cref="IEventCompliance"/> to release PII content with.</param>
    /// <param name="expandoObjectConverter">The <see cref="IExpandoObjectConverter"/> to render the state with.</param>
    /// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> content is serialized with.</param>
    /// <param name="bounds">The optional range and pagination state.</param>
    /// <param name="maxSnapshotsPerPage">The maximum and default size of a bounded page.</param>
    /// <returns>The snapshots, oldest first.</returns>
    /// <exception cref="ReadModelSnapshotsRefused">The snapshot bounds or continuation cannot be used.</exception>
    /// <remarks>
    /// Only a projection-backed read model has snapshots the server can produce - a reducer runs in the client
    /// that declared it, so the server has nothing to fold and answers with none.
    /// <para>
    /// Both groupings are one pass over the same events, carrying the state forward - they differ only in how
    /// often a snapshot is taken from it.
    /// </para>
    /// </remarks>
    internal static async Task<IEnumerable<ReadModelSnapshot>> Read(
        Concepts.ReadModels.ReadModelIdentifier readModelIdentifier,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        string readModelKey,
        ReadModelSnapshotGrouping grouping,
        IGrainFactory grainFactory,
        IStorage storage,
        IEventCompliance eventCompliance,
        IExpandoObjectConverter expandoObjectConverter,
        JsonSerializerOptions jsonSerializerOptions,
        ReadModelSnapshotBounds bounds,
        int maxSnapshotsPerPage)
    {
        if (bounds.From > bounds.To)
        {
            throw new ReadModelSnapshotsRefused(ReadModelSnapshotRefusalReason.RangeInvalid, "The snapshot range starts after its end.");
        }

        if (bounds.Limit <= 0)
        {
            throw new ReadModelSnapshotsRefused(ReadModelSnapshotRefusalReason.LimitInvalid, "The snapshot limit must be greater than zero.");
        }

        var readModel = grainFactory.GetReadModel(readModelIdentifier, eventStore);
        var definition = await readModel.GetDefinition();

        if (definition.ObserverType != Concepts.ReadModels.ReadModelObserverType.Projection)
        {
            return [];
        }

        var binding = bounds.IsBounded
            ? ReadModelSnapshotContinuation.BindingFor(eventStore, @namespace, readModelIdentifier, readModelKey, eventSequenceId, grouping, bounds)
            : null;
        var pageSize = binding is not null ? Math.Min(bounds.Limit ?? maxSnapshotsPerPage, maxSnapshotsPerPage) : (int?)null;
        var history = await ReadHistory(
            definition.ObserverIdentifier,
            eventStore,
            @namespace,
            eventSequenceId,
            readModelKey,
            grainFactory,
            storage,
            eventCompliance,
            jsonSerializerOptions,
            bounds,
            binding);
        if (history is null)
        {
            return [];
        }

        IEnumerable<(CorrelationId CorrelationId, List<AppendedEvent> Events)> groups = grouping == ReadModelSnapshotGrouping.Event
            ? history.Events.Select(appendedEvent => (appendedEvent.Context.CorrelationId, new List<AppendedEvent> { appendedEvent }))
            : GroupByCorrelation(history.Events);

        var snapshots = new List<ReadModelSnapshot>();
        var state = new ExpandoObject();

        foreach (var (correlationId, events) in groups)
        {
            var first = events[0].Context.SequenceNumber.Value;
            if (history.Page is { } page && snapshots.Count == pageSize)
            {
                var fingerprint = page.VerifiedFingerprint ?? ReadModelSnapshotContinuation.FingerprintFor(history.ProjectionDefinition, history.ReadModelDefinition);
                snapshots[^1] = snapshots[^1] with
                {
                    ContinuationToken = ReadModelSnapshotContinuation.Encode(page.Upper, first, fingerprint, binding!)
                };
                break;
            }

            state = await history.Projection.ProcessForSingleReadModel(@namespace, state, events);
            if (first < history.Page?.From)
            {
                continue;
            }

            var displayedEvents = history.UsesPinnedDelivery
                ? await eventCompliance.ReleaseForExternalObserver(events, history.EventTypeSchemas)
                : events.ToArray();

            snapshots.Add(new ReadModelSnapshot(
                events[0].Context.Occurred,
                correlationId,
                Serialize(state, history.ReadModelDefinition, expandoObjectConverter, jsonSerializerOptions),
                displayedEvents.Select(appendedEvent => PublicEventContentRedactor.Redact(appendedEvent, jsonSerializerOptions)).Select(appendedEvent => new Event(
                    appendedEvent.Context.ToApi(),
                    SerializeEvent(appendedEvent, history.EventTypeSchemas, jsonSerializerOptions)))));
        }

        return snapshots;
    }

    /// <summary>
    /// Reads the events that shaped one read model instance, ready for the projection's release policy.
    /// </summary>
    /// <param name="projectionId">The projection that produces the read model.</param>
    /// <param name="eventStore">The event store the read model lives in.</param>
    /// <param name="namespace">The namespace the read model lives in.</param>
    /// <param name="eventSequenceId">The event sequence to read from.</param>
    /// <param name="readModelKey">The key of the instance to read the history of.</param>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to resolve the projection with.</param>
    /// <param name="storage">The <see cref="IStorage"/> to read events and definitions from.</param>
    /// <param name="eventCompliance">The <see cref="IEventCompliance"/> to release PII content with.</param>
    /// <param name="jsonSerializerOptions">The content serialization options.</param>
    /// <param name="bounds">The optional range and pagination state.</param>
    /// <param name="binding">The request binding for a bounded query, otherwise null.</param>
    /// <returns>The events behind the instance, with what is needed to project them, or null for an empty sequence in a bounded query.</returns>
    /// <remarks>
    /// A read model's key is only the event source id when the projection does not say otherwise. Where it does -
    /// a projection keyed on an event property, say - narrowing the sequence by event source finds nothing, and
    /// the instance looks like it has no history at all. Narrowing stays the fast path for the projections it is
    /// actually right for; the rest read the sequence and let the projection say which events resolved to this key.
    /// </remarks>
    static async Task<ProjectedReadModelHistory?> ReadHistory(
        string projectionId,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceId eventSequenceId,
        string readModelKey,
        IGrainFactory grainFactory,
        IStorage storage,
        IEventCompliance eventCompliance,
        JsonSerializerOptions jsonSerializerOptions,
        ReadModelSnapshotBounds bounds,
        string? binding)
    {
        var eventSequenceStorage = storage
            .GetEventStore(eventStore)
            .GetNamespace(@namespace)
            .GetEventSequence(eventSequenceId);

        var projection = grainFactory.GetGrain<IProjection>(new ProjectionKey(projectionId, eventStore));
        var definition = await projection.GetDefinition();
        var readModelDefinition = await storage.GetEventStore(eventStore).ReadModels.Get(definition.ReadModel);
        var continuation = binding is not null && !string.IsNullOrEmpty(bounds.ContinuationToken)
            ? ReadModelSnapshotContinuation.Decode(bounds.ContinuationToken, binding)
            : null;
        var fingerprint = continuation is null ? null : ReadModelSnapshotContinuation.FingerprintFor(definition, readModelDefinition);
        var page = binding is null ? null : await GetPageWindow(bounds, continuation, fingerprint, eventSequenceStorage);
        if (binding is not null && page is null)
        {
            return null;
        }

        var eventTypes = definition.SubscribesToAllEvents ? [] : await projection.GetEventTypes();

        var allEventsKey = definition.FromEvery.Key;
        var allEventsKeyIsEventSourceId = allEventsKey is null || string.IsNullOrEmpty(allEventsKey.Value) || allEventsKey.Value == WellKnownExpressions.EventSourceId;
        var keyIsEventSourceId = definition.From.Values.All(from => from.Key is null || string.IsNullOrEmpty(from.Key.Value)) &&
            (!definition.SubscribesToAllEvents || allEventsKeyIsEventSourceId);

        var cursor = keyIsEventSourceId
            ? await eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, readModelKey, eventTypes: eventTypes)
            : await eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, eventTypes: eventTypes);

        var allEvents = new List<AppendedEvent>();
        using (cursor)
        {
            while (await cursor.MoveNext())
            {
                if (page is null)
                {
                    allEvents.AddRange(cursor.Current.Select(@event => PublicEventContentRedactor.Redact(@event, jsonSerializerOptions)));
                }
                else if (AppendBoundedBatch(cursor.Current, page.Upper, jsonSerializerOptions, allEvents))
                {
                    break;
                }
            }
        }

        if (!keyIsEventSourceId)
        {
            allEvents = [.. await projection.GetEventsForKey(@namespace, readModelKey, allEvents)];
        }

        var eventTypeSchemas = await storage.GetEventStore(eventStore).EventTypes.GetFor(allEvents.Select(_ => _.Context.EventType).Distinct());
        var schemas = eventTypeSchemas.ToDictionary(_ => _.Type);
        var usesPinnedDelivery = !definition.SubscribesToAllEvents && definition.GenerationDelivery == EventGenerationDelivery.Pinned;

        // Pinned projection inputs stay protected: generation release selects or re-derives content before
        // decrypting it. Decrypt their stored-history display separately, never feeding it back to the projection.
        var projectionEvents = usesPinnedDelivery ? allEvents.ToArray() : await eventCompliance.Release(allEvents, schemas);

        return new(projection, definition, readModelDefinition, [.. projectionEvents.Select(@event => PublicEventContentRedactor.Redact(@event, jsonSerializerOptions)).OrderBy(_ => _.Context.SequenceNumber)], usesPinnedDelivery, schemas, page);
    }

    static async Task<PageWindow?> GetPageWindow(
        ReadModelSnapshotBounds bounds,
        ReadModelSnapshotContinuation.Token? continuation,
        string? fingerprint,
        IEventSequenceStorage eventSequenceStorage)
    {
        var tail = await eventSequenceStorage.GetTailSequenceNumber();
        if (continuation is not null)
        {
            if (continuation.Fingerprint != fingerprint || !TailCovers(tail, continuation.Upper))
            {
                throw new ReadModelSnapshotsRefused(ReadModelSnapshotRefusalReason.ContinuationStale, "The definitions or event sequence have changed since this snapshot page was issued.");
            }

            return new(continuation.Upper, continuation.Next, continuation.Fingerprint);
        }

        return tail.IsActualValue ? new(Math.Min(bounds.To ?? tail.Value, tail.Value), bounds.From ?? EventSequenceNumber.First.Value, null) : null;
    }

    static bool TailCovers(EventSequenceNumber tail, ulong sequenceNumber) => tail.IsActualValue && tail.Value >= sequenceNumber;

    static bool AppendBoundedBatch(IEnumerable<AppendedEvent> batch, ulong upper, JsonSerializerOptions jsonSerializerOptions, List<AppendedEvent> events)
    {
        var passedUpper = false;
        foreach (var appendedEvent in batch)
        {
            if (appendedEvent.Context.SequenceNumber.Value > upper)
            {
                passedUpper = true;
            }
            else
            {
                events.Add(PublicEventContentRedactor.Redact(appendedEvent, jsonSerializerOptions));
            }
        }

        return passedUpper;
    }

    /// <summary>
    /// Groups events by the correlation they were appended under, keeping the order they arrived in.
    /// </summary>
    /// <param name="events">The events to group.</param>
    /// <returns>Each correlation with its events, ordered.</returns>
    static IEnumerable<(CorrelationId CorrelationId, List<AppendedEvent> Events)> GroupByCorrelation(IEnumerable<AppendedEvent> events) =>
        events
            .GroupBy(appendedEvent => appendedEvent.Context.CorrelationId)
            .Select(group => (group.Key, group.OrderBy(appendedEvent => appendedEvent.Context.SequenceNumber).ToList()));

    static string SerializeEvent(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> schemas, JsonSerializerOptions options)
    {
        var content = schemas.TryGetValue(@event.Context.EventType, out var schema)
            ? ReleasedClientValues.Normalize(@event.Content, schema.Schema)
            : @event.Content;
        return JsonSerializer.Serialize(content, options);
    }

    static string Serialize(
        ExpandoObject state,
        Concepts.ReadModels.ReadModelDefinition readModelDefinition,
        IExpandoObjectConverter expandoObjectConverter,
        JsonSerializerOptions jsonSerializerOptions)
    {
        var schema = readModelDefinition.GetSchemaForLatestGeneration();
        var json = expandoObjectConverter.ToJsonObject(state, schema);
        return ReleasedClientValues.NormalizeReadModel(json, schema).ToJsonString(jsonSerializerOptions);
    }

    /// <summary>
    /// The events behind one read model instance, with what is needed to project them.
    /// </summary>
    /// <param name="Projection">The projection that produces the read model.</param>
    /// <param name="ProjectionDefinition">The projection's definition, for binding the continuation.</param>
    /// <param name="ReadModelDefinition">The read model's definition, for serializing against its schema.</param>
    /// <param name="Events">The events that shaped the instance, oldest first, protected for pinned delivery.</param>
    /// <param name="UsesPinnedDelivery">Whether generation release owns decryption of projection inputs.</param>
    /// <param name="EventTypeSchemas">Schemas for releasing stored events for display.</param>
    /// <param name="Page">The sequence number window for a bounded request, otherwise null.</param>
    record ProjectedReadModelHistory(
        IProjection Projection,
        ProjectionDefinition ProjectionDefinition,
        Concepts.ReadModels.ReadModelDefinition ReadModelDefinition,
        IReadOnlyList<AppendedEvent> Events,
        bool UsesPinnedDelivery,
        IDictionary<Concepts.Events.EventType, EventTypeSchema> EventTypeSchemas,
        PageWindow? Page);

    record PageWindow(ulong Upper, ulong From, string? VerifiedFingerprint);
}
