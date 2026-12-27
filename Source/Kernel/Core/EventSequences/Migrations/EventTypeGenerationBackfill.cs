// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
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
/// <param name="storageErrors">The storage failure classifier.</param>
/// <param name="recordScanClosed">Persists whether the scan is closed.</param>
internal class EventTypeGenerationBackfill(
    IStorage storage,
    IEventTypeMigrations migrations,
    IJsonSchemaMetadataManager metadataManager,
    IExpandoObjectConverter converter,
    IEventHashCalculator hashCalculator,
    IStorageErrorClassifier storageErrors,
    Func<bool, Task> recordScanClosed)
{
    const int MaximumRefusedWritesInARow = 100;
    const int MaximumFailureSamples = 100;
    const string RerunInstruction = "run RerunEventTypeGenerationBackfill for this event type and namespace";

    int _refusedWritesInARow;

    /// <summary>Reports why the scan stopped without exposing exception details.</summary>
    /// <param name="logger">The step logger.</param>
    /// <param name="exception">The failure that stopped the scan.</param>
    /// <param name="storageUnavailable">Whether a storage or key store operation failed.</param>
    /// <returns>A failed step result with a safe diagnostic.</returns>
    internal static JobStepResult ReportStopped(ILogger logger, Exception exception, bool storageUnavailable) =>
        ReportStoppedBecause(logger, exception, storageUnavailable ? "storage or the key store failed" : "the failure could not be tied to one event");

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
        try
        {
            return await PerformScan(eventStore, @namespace, eventTypeId, logger, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return JobStepResult.Failed(PerformJobStepError.CancelledWithNoResult());
        }
        catch (Exception exception)
        {
            return ReportStopped(logger, exception, storageErrors.IsTransient(exception));
        }
    }

    static JobStepResult ReportStoppedBecause(ILogger logger, Exception exception, string reason)
    {
        var exceptionType = exception.GetType().Name;
        logger.BackfillScanStopped(reason, exceptionType);
        return JobStepResult.Failed($"Generation backfill stopped because {reason} ({exceptionType}); the scan did not finish and no event is reported as skipped; {RerunInstruction}");
    }

    static string DescribeFailures(
        EventTypeId eventTypeId,
        EventStoreNamespaceName @namespace,
        IReadOnlyCollection<(EventSequenceId Sequence, EventSequenceNumber Number)> failures,
        string reason)
    {
        var sample = string.Join(", ", failures
            .OrderBy(entry => entry.Sequence.Value, StringComparer.Ordinal)
            .ThenBy(entry => entry.Number.Value)
            .Take(MaximumFailureSamples)
            .Select(entry => $"{entry.Sequence}#{entry.Number}"));
        var remainder = failures.Count > MaximumFailureSamples ? $" and {failures.Count - MaximumFailureSamples} more" : string.Empty;
        return $"Could not add generations to {failures.Count} events of type {eventTypeId} in namespace {@namespace} {reason}: {sample}{remainder}; {RerunInstruction}";
    }

    static TException? FindCause<TException>(Exception? exception)
        where TException : Exception
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is TException match) return match;
        }

        return null;
    }

    static EventTypeGeneration SourceGeneration(StoredEventGenerations observed, bool isRevised, bool sourceIsAppended)
    {
        if (isRevised)
        {
            return observed.RevisedGeneration!;
        }

        return sourceIsAppended ? observed.AppendedGeneration! : observed.Content.Keys.MaxBy(_ => _.Value)!;
    }

    async Task<JobStepResult> PerformScan(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventTypeId eventTypeId, ILogger logger, CancellationToken cancellationToken)
    {
        _refusedWritesInARow = 0;
        await recordScanClosed(false);
        var store = storage.GetEventStore(eventStore);
        var definition = await store.EventTypes.GetDefinition(eventTypeId);
        var namespaceStorage = store.GetNamespace(@namespace);
        var protectedMigrations = new ProtectedEventTypeMigrations(store.EventTypes, migrations, metadataManager, converter);
        var covered = new HashSet<EventTypeGeneration>();
        var conflicted = new HashSet<(EventSequenceId Sequence, EventSequenceNumber Number)>();
        var failed = new Dictionary<(EventSequenceId Sequence, EventSequenceNumber Number), string>();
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

                var stopped = await ScanPass(id, sequence, protectedMigrations, definition, version, eventStore, @namespace, logger, conflicted, failed, cancellationToken);
                if (stopped is not null)
                {
                    return stopped;
                }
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

        // Report only failures still present after the last pass, and never report skips for a stopped scan.
        var errors = new List<string>();
        if (conflicted.Count > 0)
        {
            foreach (var (sequence, number) in conflicted)
            {
                logger.BackfillConflicted(number, sequence, @namespace, eventTypeId);
            }

            logger.BackfillSkippedEvents(eventTypeId, @namespace, conflicted.Count);
            errors.Add(DescribeFailures(eventTypeId, @namespace, conflicted, "after repeated concurrent write conflicts"));
        }

        if (failed.Count > 0)
        {
            foreach (var (entry, exceptionType) in failed)
            {
                logger.BackfillEventSkipped(entry.Number, entry.Sequence, @namespace, eventTypeId, exceptionType);
            }

            logger.BackfillMigrationFailures(eventTypeId, @namespace, failed.Count);
            errors.Add(DescribeFailures(eventTypeId, @namespace, failed.Keys, "because they could not be migrated"));
        }

        return errors.Count > 0 ? JobStepResult.Failed(errors.ToArray()) : JobStepResult.Succeeded(null);
    }

    async Task<JobStepResult?> ScanPass(
        EventSequenceId id,
        IEventSequenceStorage sequence,
        ProtectedEventTypeMigrations protectedMigrations,
        EventTypeDefinition definition,
        EventTypeMigrationsVersion version,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        ILogger logger,
        HashSet<(EventSequenceId Sequence, EventSequenceNumber Number)> conflicted,
        Dictionary<(EventSequenceId Sequence, EventSequenceNumber Number), string> failed,
        CancellationToken cancellationToken)
    {
        EventType[] eventTypes = [new(definition.Id, EventTypeGeneration.First)];
        using var cursor = await sequence.GetFromSequenceNumber(EventSequenceNumber.First, eventTypes: eventTypes, cancellationToken: cancellationToken);
        while (!cancellationToken.IsCancellationRequested && await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                var number = @event.Context.SequenceNumber;
                bool conflict;
                try
                {
                    conflict = await BackfillEvent(sequence, protectedMigrations, definition, version, eventStore, @namespace, number, logger);
                }
                catch (Exception exception)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var (stopped, skippable) = await ClassifyFailure(sequence, number, eventTypes, logger, exception, cancellationToken);
                    if (stopped is not null)
                    {
                        return stopped;
                    }

                    if (_refusedWritesInARow >= MaximumRefusedWritesInARow * 1000)
                    {
                        return ReportStoppedBecause(logger, skippable!, $"the storage refused {_refusedWritesInARow} writes in a row");
                    }

                    conflicted.Remove((id, number));
                    failed[(id, number)] = skippable!.GetType().Name;
                    continue;
                }

                failed.Remove((id, number));
                if (conflict)
                {
                    conflicted.Add((id, number));
                }
                else
                {
                    conflicted.Remove((id, number));
                }
            }
        }

        return null;
    }

    async Task<(JobStepResult? Stopped, Exception? Skippable)> ClassifyFailure(
        IEventSequenceStorage sequence,
        EventSequenceNumber number,
        EventType[] eventTypes,
        ILogger logger,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var unavailable = (Exception?)FindCause<EncryptionKeyFenceUnavailable>(exception) ?? FindCause<EncryptionKeyStorageUnavailable>(exception);
        if (unavailable is not null)
        {
            return (ReportStopped(logger, unavailable, true), null);
        }

        // An erasure that completes during the migration is found after the release, outside the metadata failure.
        if (FindCause<EncryptionKeyErased>(exception) is { } erased)
        {
            return (ReportStopped(logger, erased, false), null);
        }

        if (FindCause<SchemaMetadataActionFailed>(exception) is { } metadata)
        {
            var cause = metadata.InnerException ?? metadata;
            if (FindCause<EncryptionEnvelopeBindingFailed>(cause) is { } binding)
            {
                return (null, binding);
            }

            if (UnrecoverableProtectedValueReporter.Find(cause) is { } unrecoverable)
            {
                return unrecoverable.RevisionWasRecorded ? (null, unrecoverable) : (ReportStopped(logger, unrecoverable, false), null);
            }

            return (ReportStopped(logger, cause, storageErrors.IsTransient(cause)), null);
        }

        if (storageErrors.IsTransient(exception))
        {
            return (ReportStopped(logger, exception, true), null);
        }

        try
        {
            // The next event may already be buffered, so use an independent storage read.
            _ = await sequence.GetNextSequenceNumberGreaterOrEqualThan(number.Next(), eventTypes);
        }
        catch (Exception readFailure)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return (ReportStopped(logger, readFailure, true), null);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return (null, exception);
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
                if (attempt > 0)
                {
                    // Another writer stored the generations after our first read, so the storage accepts writes.
                    _refusedWritesInARow = 0;
                }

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

            // Count the write as refused until the storage answers. A conflict does not show that it accepts writes.
            _refusedWritesInARow++;
            if (await sequence.TryAddGenerations(observed, additions))
            {
                _refusedWritesInARow = 0;
                return false;
            }

            _refusedWritesInARow--;
        }

        return true;
    }
}
