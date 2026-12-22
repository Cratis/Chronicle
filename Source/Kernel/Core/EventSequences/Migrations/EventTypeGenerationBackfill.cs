// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.Migrations;

/// <summary>
/// Adds missing generations using protected base content, never revision-delivery content.
/// </summary>
/// <param name="storage">The storage for event definitions and sequences.</param>
/// <param name="migrations">The plaintext migration engine.</param>
/// <param name="metadataManager">Generation-specific release and protection.</param>
/// <param name="converter">The schema-guided content converter.</param>
/// <param name="hashCalculator">The content hash calculator.</param>
/// <param name="recordScanClosed">Persists whether the scan is closed.</param>
internal class EventTypeGenerationBackfill(
    IStorage storage,
    IEventTypeMigrations migrations,
    IJsonSchemaMetadataManager metadataManager,
    IExpandoObjectConverter converter,
    IEventHashCalculator hashCalculator,
    Func<bool, Task> recordScanClosed)
{
    const int MaximumConflictSamples = 20;

    /// <summary>
    /// Backfills every event sequence of the namespace, scanning again when a pass finds a new generation.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventTypeId">The type being backfilled.</param>
    /// <param name="logger">The job step's logger.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The job step result.</returns>
    internal async Task<JobStepResult> Perform(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventTypeId eventTypeId, ILogger logger, CancellationToken cancellationToken)
    {
        await recordScanClosed(false);
        var store = storage.GetEventStore(eventStore);
        var definition = await store.EventTypes.GetDefinition(eventTypeId);
        var namespaceStorage = store.GetNamespace(@namespace);
        var protectedMigrations = new ProtectedEventTypeMigrations(store.EventTypes, migrations, metadataManager, converter);
        var covered = new HashSet<EventTypeGeneration>();
        var conflicted = new HashSet<(EventSequenceId Sequence, EventSequenceNumber Number)>();
        var closed = false;
        var completed = false;
        while (!cancellationToken.IsCancellationRequested)
        {
            var listedSequences = await namespaceStorage.GetEventSequences();
            var sequences = listedSequences
                .Where(id => id != EventSequenceId.Log)
                .Distinct()
                .OrderBy(id => id.Value, StringComparer.Ordinal)
                .Prepend(EventSequenceId.Log)
                .Select(id => (Id: id, Storage: namespaceStorage.GetEventSequence(id)))
                .ToArray();
            var version = EventTypeMigrationsVersion.For(definition.Migrations);
            await store.EventTypes.RecordMigrationsVersion(eventTypeId, version, definition.Migrations);
            foreach (var (id, sequence) in sequences)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                await ScanPass(id, sequence, protectedMigrations, definition, version, eventStore, @namespace, logger, conflicted, cancellationToken);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            covered.UnionWith(definition.Generations.Select(generation => generation.Generation));
            definition = await store.EventTypes.GetDefinition(eventTypeId);
            if (definition.Generations.Any(generation => !covered.Contains(generation.Generation)))
            {
                continue;
            }

            if (!closed && !cancellationToken.IsCancellationRequested)
            {
                // Once closed, registrations can start a new job. This read covers those that still deferred to us.
                await recordScanClosed(true);
                closed = true;
                definition = await store.EventTypes.GetDefinition(eventTypeId);
                if (definition.Generations.Any(generation => !covered.Contains(generation.Generation)))
                {
                    continue;
                }
            }

            completed = !cancellationToken.IsCancellationRequested;
            break;
        }

        if (!completed)
        {
            return JobStepResult.Failed(PerformJobStepError.CancelledWithNoResult());
        }

        if (conflicted.Count > 0)
        {
            logger.BackfillSkippedEvents(eventTypeId, @namespace, conflicted.Count);
            return JobStepResult.Failed(DescribeConflicts(eventTypeId, @namespace, conflicted));
        }

        return JobStepResult.Succeeded(null);
    }

    static string DescribeConflicts(EventTypeId eventTypeId, EventStoreNamespaceName @namespace, HashSet<(EventSequenceId Sequence, EventSequenceNumber Number)> conflicted)
    {
        var sample = string.Join(", ", conflicted
            .OrderBy(entry => entry.Sequence.Value, StringComparer.Ordinal)
            .ThenBy(entry => entry.Number.Value)
            .Take(MaximumConflictSamples)
            .Select(entry => $"{entry.Sequence}#{entry.Number}"));
        var remainder = conflicted.Count > MaximumConflictSamples ? $" and {conflicted.Count - MaximumConflictSamples} more" : string.Empty;
        return $"Could not add generations to {conflicted.Count} events of type {eventTypeId} in namespace {@namespace} after repeated concurrent write conflicts: {sample}{remainder}; run RerunEventTypeGenerationBackfill for this event type and namespace";
    }

    static EventTypeGeneration SourceGeneration(StoredEventGenerations observed, bool isRevised, bool sourceIsAppended)
    {
        if (isRevised)
        {
            return observed.RevisedGeneration!;
        }

        return sourceIsAppended ? observed.AppendedGeneration! : observed.Content.Keys.MaxBy(_ => _.Value)!;
    }

    async Task ScanPass(
        EventSequenceId id,
        IEventSequenceStorage sequence,
        ProtectedEventTypeMigrations protectedMigrations,
        EventTypeDefinition definition,
        EventTypeMigrationsVersion version,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ILogger logger,
        HashSet<(EventSequenceId Sequence, EventSequenceNumber Number)> conflicted,
        CancellationToken cancellationToken)
    {
        using var cursor = await sequence.GetFromSequenceNumber(EventSequenceNumber.First, eventTypes: [new(definition.Id, EventTypeGeneration.First)], cancellationToken: cancellationToken);
        while (!cancellationToken.IsCancellationRequested && await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                var number = @event.Context.SequenceNumber;
                if (await BackfillEvent(sequence, protectedMigrations, definition, version, eventStore, @namespace, number, logger))
                {
                    conflicted.Add((id, number));
                }
                else
                {
                    conflicted.Remove((id, number));
                }
            }
        }
    }

    async Task<bool> BackfillEvent(
        IEventSequenceStorage sequence,
        ProtectedEventTypeMigrations protectedMigrations,
        EventTypeDefinition definition,
        EventTypeMigrationsVersion version,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventSequenceNumber number,
        ILogger logger)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var observed = await sequence.GetStoredGenerations(number);
            if (observed is null || observed.EventTypeId != definition.Id || observed.Content.Count == 0)
            {
                return false;
            }

            var missing = definition.Generations.Select(_ => _.Generation).Except(observed.Content.Keys).ToHashSet();
            if (missing.Count == 0)
            {
                return false;
            }

            var isRevised = observed.RevisedGeneration is not null && observed.RevisedContent is not null;
            var sourceIsAppended = !isRevised && observed.AppendedGeneration is { } appended && observed.Content.ContainsKey(appended);
            var source = SourceGeneration(observed, isRevised, sourceIsAppended);
            if (!isRevised && !sourceIsAppended && observed.AppendedGeneration is not null)
            {
                logger.AppendedContentMissing(number, observed.AppendedGeneration);
            }

            var sourceDefinition = definition.Generations.FirstOrDefault(_ => _.Generation == source);
            if (sourceDefinition is null)
            {
                logger.SourceGenerationNotDefined(number, definition.Id, source);
                return false;
            }

            var json = JsonNode.Parse(isRevised ? observed.RevisedContent! : observed.Content[source])!.AsObject();
            var schema = sourceDefinition.Schema;
            var protectedEvent = converter.ToExpandoObject(json, schema);
            var subject = observed.Subject.IsSet ? observed.Subject.Value : observed.EventSourceId.Value;
            var content = await protectedMigrations.Migrate(eventStore, @namespace, new EventType(definition.Id, source), json, protectedEvent, subject, definition);
            var provenance = new GenerationProvenance(source, sourceIsAppended, version);
            var additions = content.Where(_ => missing.Contains(_.Key)).Select(_ => new GenerationToAdd(
                _.Key, _.Value, hashCalculator.Calculate(definition.Id, observed.EventSourceId, _.Value), provenance)).ToArray();
            if (await sequence.TryAddGenerations(observed, additions))
            {
                return false;
            }
        }

        logger.BackfillConflicted(number, definition.Id);
        return true;
    }
}
