// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;
extern alias KernelGrpc;

using System.Text.Json.Nodes;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Testing.Events;
using KernelEvents = KernelConcepts::Cratis.Chronicle.Concepts.Events;
using KernelSequences = KernelCore::Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Testing.ReadModels;

/// <summary>
/// Preserves synthetic scenario contexts while preparing generation-aware kernel delivery.
/// </summary>
internal static class ReadModelEvents
{
    /// <summary>
    /// Gets the sequence used for synthetic input, separate from events appended by application code.
    /// </summary>
    internal static readonly KernelConcepts::Cratis.Chronicle.Concepts.EventSequences.EventSequenceId SequenceId = new("testing-read-model-input");

    /// <summary>
    /// Migrates seeded input and stores each sequence slot only once across repeated folds.
    /// </summary>
    /// <param name="store">The shared test store.</param>
    /// <param name="events">Seeded input.</param>
    /// <param name="contexts">Optional original client contexts.</param>
    /// <param name="persist">Whether to persist synthetic input; false uses the existing event log.</param>
    /// <param name="seededEvents">Optional routed synthetic input, used when original contexts are not supplied.</param>
    /// <param name="inputSequenceId">Optional isolated sequence for appended scenario input.</param>
    /// <returns>The delivered kernel events and their shared storage.</returns>
    /// <exception cref="SyntheticEventAppendFailed">A synthetic position was already occupied.</exception>
    internal static async Task<(KernelEvents::AppendedEvent[] Events, IEventSequenceStorage Storage)> Prepare(
        EventStoreForTesting store,
        IReadOnlyList<(EventSourceId EventSourceId, object Event)> events,
        IReadOnlyList<EventContext>? contexts = null,
        bool persist = true,
        IReadOnlyList<ReadModelEvent>? seededEvents = null,
        EventSequenceId? inputSequenceId = null)
    {
        var root = store.TestingStore;
        var sequenceId = new KernelConcepts::Cratis.Chronicle.Concepts.EventSequences.EventSequenceId(inputSequenceId?.Value ?? (persist ? SequenceId.Value : store.EventLog.Id.Value));
        var sequence = root.Store.GetNamespace(new(root.Namespace.Value)).GetEventSequence(sequenceId);
        var prepared = await PrepareForSequence(store.EventTypes, store.EventSerializer, root.Store.EventTypes, sequence, events, contexts, persist, seededEvents);
        return (prepared, sequence);
    }

    /// <summary>
    /// Prepares projection events using only an isolated sequence and local event metadata.
    /// </summary>
    /// <param name="eventTypes">The discovered event types.</param>
    /// <param name="serializer">The event serializer.</param>
    /// <param name="schemas">The event schemas and migrations.</param>
    /// <param name="storage">The input sequence.</param>
    /// <param name="events">The ordered input.</param>
    /// <param name="contexts">Optional original contexts.</param>
    /// <param name="persist">Whether to write the events to the input sequence.</param>
    /// <param name="seededEvents">Optional routing for synthetic events.</param>
    /// <returns>The events prepared for delivery.</returns>
    /// <exception cref="SyntheticEventAppendFailed">A synthetic position was already occupied.</exception>
    internal static async Task<KernelEvents::AppendedEvent[]> PrepareForSequence(
        IEventTypes eventTypes,
        IEventSerializer serializer,
        IEventTypesStorage schemas,
        IEventSequenceStorage storage,
        IReadOnlyList<(EventSourceId EventSourceId, object Event)> events,
        IReadOnlyList<EventContext>? contexts = null,
        bool persist = true,
        IReadOnlyList<ReadModelEvent>? seededEvents = null)
    {
        var converter = new ExpandoObjectConverter(new TypeFormats());

        // This overload delivers migrations from the explicit event type definition, not from a store.
        var migrations = new KernelSequences::Migrations.EventTypeMigrations(null!, converter);
        var calculator = new KernelSequences::EventHashCalculator();
        var storedCount = (await storage.GetCount()).Value;
        var result = new KernelEvents::AppendedEvent[events.Count];
        for (var index = 0; index < events.Count; index++)
        {
            var input = events[index];
            var type = eventTypes.GetEventTypeFor(input.Event.GetType());
            var kernelType = new KernelEvents::EventType(new(type.Id.Value), new(type.Generation.Value));
            var schema = await schemas.GetFor(kernelType.Id, kernelType.Generation);
            var serialized = await serializer.Serialize(input.Event);

            // Projection keys are case-sensitive even if the client serializer isn't.
            var json = JsonNode.Parse(serialized.ToJsonString(), new JsonNodeOptions { PropertyNameCaseInsensitive = false })!.AsObject();
            var content = converter.ToExpandoObject(json, schema.Schema);
            var generations = await migrations.MigrateToAllGenerations(await schemas.GetDefinition(kernelType.Id), kernelType, json, content);
            var originalContext = contexts is null ? null : KernelGrpc::Cratis.Chronicle.Services.Events.EventContextConverters.ToChronicle(contexts[index].ToContract());
            var context = (originalContext ?? KernelEvents::EventContext.Empty) with
            {
                EventType = kernelType,
                EventSourceId = new(input.EventSourceId.Value),
                EventSourceType = contexts is not null ? new(contexts[index].EventSourceType.Value) : new((seededEvents?[index].EventSourceType ?? EventSourceType.Default).Value),
                EventStreamType = contexts is not null ? new(contexts[index].EventStreamType.Value) : new((seededEvents?[index].EventStreamType ?? EventStreamType.All).Value),
                EventStreamId = contexts is not null ? new(contexts[index].EventStreamId.Value) : new((seededEvents?[index].EventStreamId ?? EventStreamId.Default).Value),
                Tags = contexts is not null
                    ? contexts[index].Tags.Select(tag => new KernelEvents::Tag(tag.Value)).ToArray()
                    : (seededEvents?[index].Tags ?? input.Event.GetType().GetTags().ToArray()).Select(tag => new KernelEvents::Tag(tag)).ToArray(),
                SequenceNumber = contexts is null ? new((ulong)index) : new(contexts[index].SequenceNumber.Value),
                Occurred = contexts is null ? KernelEvents::EventContext.Empty.Occurred.AddTicks(index) : contexts[index].Occurred
            };
            var hashes = generations.ToDictionary(pair => pair.Key, pair => calculator.Calculate(kernelType.Id, context.EventSourceId, pair.Value));
            if (persist && (ulong)index >= storedCount)
            {
                var appended = await storage.Append(context.SequenceNumber, context.EventSourceType, context.EventSourceId, context.EventStreamType, context.EventStreamId, kernelType, context.CorrelationId, context.Causation, [], context.Tags, context.Occurred, generations, hashes);
                if (appended.TryGetError(out var error)) throw new SyntheticEventAppendFailed(error.ToString()!);
            }
            var latest = eventTypes.All.Where(candidate => candidate.Id == type.Id).MaxBy(candidate => candidate.Generation.Value)!;
            var generation = new KernelEvents::EventTypeGeneration(latest.Generation.Value);
            result[index] = new(context with { EventType = new(kernelType.Id, generation) }, generations[generation]);
        }

        return result;
    }
}
