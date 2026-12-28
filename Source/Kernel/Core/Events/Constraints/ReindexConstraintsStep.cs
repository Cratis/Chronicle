// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Dynamic;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents a step for reindexing changed constraint indexes.
/// </summary>
/// <param name="state"><see cref="IPersistentState{TState}"/> for managing state of the job step.</param>
/// <param name="throttle">The <see cref="IJobStepThrottle"/> for limiting parallel execution.</param>
/// <param name="storage"><see cref="IStorage"/> for storage access.</param>
/// <param name="grainFactory">The thread-safe grain factory for the off-activation job worker.</param>
/// <param name="complianceManager"><see cref="IJsonSchemaMetadataManager"/> for releasing (decrypting) PII before hashing.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting between ExpandoObject and JsonObject.</param>
/// <param name="logger">The logger.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
/// <param name="reservedEventSequenceIds">The <see cref="IReservedEventSequenceIds"/> of the active storage provider.</param>
/// <remarks>
/// Closing constraints rebuild only when explicitly named by the job. Their transitions are staged before
/// writing differences. If a redacted property-sourced closing or reopening event has no recoverable scope in the
/// existing snapshot, that entire owner's rows stay untouched and a structured warning identifies the
/// constraint and event position. Other constraints still rebuild; no reopening tombstones are retained.
/// </remarks>
public partial class ReindexConstraintsStep(
    [PersistentState(nameof(ReindexConstraintsStepState), Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps)]
    IPersistentState<ReindexConstraintsStepState> state,
    IJobStepThrottle throttle,
    IStorage storage,
    IGrainFactory grainFactory,
    IJsonSchemaMetadataManager complianceManager,
    IExpandoObjectConverter expandoObjectConverter,
    ILogger<ReindexConstraintsStep> logger,
    IEventTypeSchemaCache schemaCache,
    IReservedEventSequenceIds reservedEventSequenceIds) : JobStep<ReindexConstraintsRequest, object, ReindexConstraintsStepState>(state, throttle, logger), IReindexConstraintsStep
{
    /// <summary>
    /// Reindexes a single event against a single constraint definition using the released (plaintext) content.
    /// </summary>
    /// <param name="definition">The <see cref="UniqueConstraintDefinition"/> being reindexed.</param>
    /// <param name="event">The <see cref="AppendedEvent"/> being processed.</param>
    /// <param name="content">The released (plaintext) content of the event.</param>
    /// <param name="seen">The already-cleared scopes, each paired with an unspecified event source.</param>
    /// <param name="validator">The <see cref="UniqueConstraintValidator"/> that updates the index.</param>
    /// <param name="uniqueConstraintsStorage">The <see cref="IUniqueConstraintsStorage"/> to update.</param>
    /// <param name="beforeWrite">Called before the first write to a scope.</param>
    /// <param name="personalProperties">The event's top-level properties that carry personal data.</param>
    /// <param name="beforeClaim">Receives the claimed index value before the update.</param>
    /// <param name="blanked">The paths where release blanked unavailable values.</param>
    /// <returns>Awaitable task.</returns>
    internal static async Task ReindexEvent(
        UniqueConstraintDefinition definition,
        AppendedEvent @event,
        ExpandoObject content,
        HashSet<(EventSourceId EventSourceId, string ScopeKey)> seen,
        UniqueConstraintValidator validator,
        IUniqueConstraintsStorage uniqueConstraintsStorage,
        Action? beforeWrite = null,
        IReadOnlyCollection<string>? personalProperties = null,
        Action<string>? beforeClaim = null,
        IReadOnlyList<string>? blanked = null)
    {
        var scopeKey = definition.Scope.BuildScopeKey(
            @event.Context.EventSourceType,
            @event.Context.EventStreamType,
            @event.Context.EventStreamId);

        // One step owns the complete sequence for every changed definition. Both retention modes must clear
        // the whole scope before its first event is replayed, not as each owner is encountered: a later
        // owner may still hold a stale value that an earlier owner claimed in the history being rebuilt.
        if (seen.Add((EventSourceId.Unspecified, scopeKey)))
        {
            beforeWrite?.Invoke();
            await uniqueConstraintsStorage.ClearValues(definition, scopeKey);
        }

        var context = ConstraintPersonalData.ContextFor(@event, content, personalProperties ?? [], [validator]);
        context.BlankedPaths = blanked ?? [];

        // A blanked or genuinely empty input must not create a claim. Removals still run.
        if (StoredConstraintEventContent.CannotClaim(definition, context))
        {
            return;
        }

        if (beforeClaim is not null && !definition.RemovedWith.Contains(context.EventTypeId) && definition.SupportsEventType(context.EventTypeId))
        {
            var properties = definition.GetPropertiesAndValues(context).ToList();
            if (properties.Count > 0)
            {
                beforeClaim(properties.GetValue(definition.IgnoreCasing));
            }
        }

        await context.Update(@event.Context.SequenceNumber);
    }

    /// <inheritdoc/>
    protected override Task<Result<PrepareJobStepError>> PrepareStep(ReindexConstraintsRequest request) =>
        Task.FromResult(Result.Success<PrepareJobStepError>());

    /// <inheritdoc/>
    protected override ValueTask InitializeState(ReindexConstraintsRequest request)
    {
        State.EventSequenceId = request.EventSequenceId;
        State.Changes = request.Changes.ToList();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    protected override async ValueTask<object?> CreateCancelledResultFromCurrentState(ReindexConstraintsStepState currentState)
    {
        try
        {
            var stepId = this.GetPrimaryKey(out var key);
            var jobStepKey = (JobStepKey)key!;
            var runId = new ConstraintIndexRebuildRunId(stepId, JobId: jobStepKey.JobId);
            var definitions = await storage.GetEventStore(jobStepKey.Scope).Constraints.GetDefinitions();
            var names = definitions.Where(definition => definition.AppliesTo(currentState.EventSequenceId) && currentState.Changes.Any(change => change.Name == definition.Name && (definition is ClosesStreamConstraintDefinition || (definition is UniqueConstraintDefinition && change.RequiresReindex)))).Select(definition => definition.Name).Distinct().ToArray();
            if (names.Length > 0)
            {
                await ReportRebuilt(grainFactory.GetEventSequence(currentState.EventSequenceId, jobStepKey.Scope, jobStepKey.Namespace), runId, names, ConstraintIndexRebuildOutcome.ProgressUnknown);
            }
        }
        catch (Exception error)
        {
            // No confirmed terminal delivery: retain the grain's conservative rebuilding mark.
            logger.ConstraintIndexRebuildCancellationHandoffFailed(error);
        }
        return null;
    }

    /// <inheritdoc/>
    protected override async Task<Catch<JobStepResult>> PerformStep(ReindexConstraintsStepState currentState, CancellationToken cancellationToken)
    {
        try
        {
            var stepId = this.GetPrimaryKey(out var key);
            var jobStepKey = (JobStepKey)key!;
            var runId = new ConstraintIndexRebuildRunId(stepId, Guid.NewGuid(), DateTimeOffset.UtcNow, jobStepKey.JobId);

            await RefuseWhenSharingStorageWithBuiltIn(jobStepKey, currentState.EventSequenceId);

            var eventStoreStorage = storage.GetEventStore(jobStepKey.Scope);
            var namespaceStorage = eventStoreStorage.GetNamespace(jobStepKey.Namespace);
            var uniqueConstraintsStorage = namespaceStorage.GetUniqueConstraintsStorage(currentState.EventSequenceId);

            var allConstraintDefinitions = (await eventStoreStorage.Constraints.GetDefinitions()).ToArray();
            var closingDefinitions = ResolveClosingDefinitions(currentState, allConstraintDefinitions);
            var closingReindexer = new ClosesStreamConstraintReindexer(namespaceStorage.GetClosedStreamsConstraints(currentState.EventSequenceId), logger);
            var changedDefinitions = ResolveChangedDefinitions(currentState, allConstraintDefinitions);

            if (changedDefinitions.Length == 0 && closingDefinitions.Length == 0)
            {
                return JobStepResult.Succeeded(null);
            }

            var names = changedDefinitions.Select(definition => definition.Name).Concat(closingDefinitions.Select(definition => definition.Name)).Distinct().ToArray();
            var sequence = grainFactory.GetEventSequence(currentState.EventSequenceId, jobStepKey.Scope, jobStepKey.Namespace);
            var progress = new RebuildProgress();
            var constraintNames = string.Join(", ", names.Select(name => name.Value));
            var started = Stopwatch.GetTimestamp();
            var completed = false;
            var keysUnavailable = false;
            logger.ConstraintIndexRebuildStarted(jobStepKey.Scope, jobStepKey.Namespace, currentState.EventSequenceId, constraintNames, runId.Value);
            try
            {
                await sequence.ConstraintIndexRebuildStarting(runId, names);
                await closingReindexer.Initialize(closingDefinitions);

                var tracking = CreateTracking(changedDefinitions, uniqueConstraintsStorage, progress);
                var storedContent = new StoredConstraintEventContent(jobStepKey.Scope, jobStepKey.Namespace, eventStoreStorage.EventTypes, complianceManager, expandoObjectConverter, schemaCache);
                await ReindexStoredEvents(namespaceStorage.GetEventSequence(currentState.EventSequenceId), storedContent, closingReindexer, closingDefinitions, tracking, cancellationToken);
                await closingReindexer.Commit(cancellationToken, () => progress.WroteAnything = true);
                if (!await ReportCollisions(progress, cancellationToken))
                {
                    return JobStepResult.Failed(PerformJobStepError.CancelledWithNoResult());
                }

                completed = true;
                return JobStepResult.Succeeded(null);
            }
            catch (ProtectedValueKeysUnavailable)
            {
                keysUnavailable = true;
                throw;
            }
            finally
            {
                logger.ConstraintIndexRebuildFinished(jobStepKey.Scope, jobStepKey.Namespace, currentState.EventSequenceId, constraintNames, runId.Value, completed, Stopwatch.GetElapsedTime(started));
                await HandOverRebuildProgress(sequence, runId, names, progress, keysUnavailable);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return JobStepResult.Failed(PerformJobStepError.CancelledWithNoResult());
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    static ClosesStreamConstraintDefinition[] ResolveClosingDefinitions(ReindexConstraintsStepState currentState, IConstraintDefinition[] allConstraintDefinitions)
    {
        var requestedNames = currentState.Changes.Select(change => change.Name).ToHashSet();
        return allConstraintDefinitions.OfType<ClosesStreamConstraintDefinition>()
            .Where(definition => requestedNames.Contains(definition.Name) && definition.AppliesTo(currentState.EventSequenceId)).ToArray();
    }

    static UniqueConstraintDefinition[] ResolveChangedDefinitions(ReindexConstraintsStepState currentState, IConstraintDefinition[] allConstraintDefinitions)
    {
        var constraintsByName = allConstraintDefinitions
            .OfType<UniqueConstraintDefinition>()
            .ToDictionary(_ => _.Name);

        return currentState.Changes
            .Where(_ => _.RequiresReindex)
            .Select(_ => constraintsByName.GetValueOrDefault(_.Name))
            .Where(_ => _ is not null)
            .Cast<UniqueConstraintDefinition>()

            // A constraint is only indexed for the event sequences it applies to, so a reindex must honor the
            // same scope or it would rebuild an index that appends never maintain.
            .Where(_ => _.AppliesTo(currentState.EventSequenceId))
            .ToArray();
    }

    static RebuildTracking CreateTracking(UniqueConstraintDefinition[] changedDefinitions, IUniqueConstraintsStorage uniqueConstraintsStorage, RebuildProgress progress) => new(
        changedDefinitions,
        changedDefinitions.ToDictionary(_ => _.Name, _ => new HashSet<(EventSourceId EventSourceId, string ScopeKey)>()),
        changedDefinitions.ToDictionary(_ => _.Name, _ => new UniqueConstraintValidator(_, uniqueConstraintsStorage)),
        uniqueConstraintsStorage,
        progress);

    static async Task ClearUnscopedIndexes(RebuildTracking tracking, CancellationToken cancellationToken)
    {
        foreach (var definition in tracking.Definitions.Where(definition => definition.Scope?.HasScope != true))
        {
            cancellationToken.ThrowIfCancellationRequested();
            tracking.Progress.WroteAnything = true;
            await tracking.Storage.ClearValues(definition, string.Empty);
            tracking.Seen[definition.Name].Add((EventSourceId.Unspecified, string.Empty));
        }
    }

    async Task ReindexStoredEvents(
        IEventSequenceStorage eventSequenceStorage,
        StoredConstraintEventContent storedContent,
        ClosesStreamConstraintReindexer closingReindexer,
        ClosesStreamConstraintDefinition[] closingDefinitions,
        RebuildTracking tracking,
        CancellationToken cancellationToken)
    {
        // GetFromSequenceNumber supplies an ascending sequence-number cursor in every provider. Consume
        // its batches and events sequentially so releases precede subsequent claims, including on retry.
        await ClearUnscopedIndexes(tracking, cancellationToken);
        var types = ConstraintEventTypes.For(tracking.Definitions.Cast<IConstraintDefinition>().Concat(closingDefinitions));
        if (types.Length == 0) return;

        using var cursor = await eventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, eventTypes: types, cancellationToken: cancellationToken);
        while (await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Constraint hashes must be derived from the original plaintext, so release (decrypt) any
                // PII before establishing the validation context. The append-time index write already uses
                // plaintext; reindexing must match it or a rebuilt PII index would diverge from new appends.
                var (content, blanked) = await storedContent.Release(@event, cancellationToken);
                closingReindexer.Include(@event, content, blanked);
                var personalProperties = await storedContent.PersonalPropertiesOf(@event, cancellationToken);
                await ReindexDefinitions(tracking, @event, content, personalProperties, blanked);
                tracking.Progress.ProcessedThrough = @event.Context.SequenceNumber;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    async Task RefuseWhenSharingStorageWithBuiltIn(JobStepKey jobStepKey, EventSequenceId eventSequenceId)
    {
        var value = eventSequenceId.Value;
        var builtIn = value == EventSequenceId.Log.Value ||
            value == EventSequenceId.System.Value ||
            value == EventSequenceId.Outbox.Value ||
            value == EventSequenceId.Inbox.Value;
        if (builtIn) return;

        // Any failure to resolve propagates and fails the step; nothing is written for an id that could not be verified.
        var destination = await reservedEventSequenceIds.WellKnownDestinationOf(jobStepKey.Scope, jobStepKey.Namespace, eventSequenceId);
        if (destination is not null)
        {
            throw new ReservedEventSequenceName(eventSequenceId);
        }
    }

    async Task ReindexDefinitions(RebuildTracking tracking, AppendedEvent @event, ExpandoObject content, IReadOnlyCollection<string> personalProperties, IReadOnlyList<string> blanked)
    {
        foreach (var definition in tracking.Definitions)
        {
            string? claimedValue = null;
            try
            {
                await ReindexEvent(definition, @event, content, tracking.Seen[definition.Name], tracking.Validators[definition.Name], tracking.Storage, () => tracking.Progress.WroteAnything = true, personalProperties, value => claimedValue = value, blanked);
            }
            catch (DuplicateUniqueConstraintValue error)
            {
                tracking.Progress.RecordCollision(definition.Name, claimedValue, @event.Context.SequenceNumber);
                logger.SkippingDuplicateUniqueConstraintClaim(definition.Name, @event.Context.SequenceNumber, error);
            }
        }
    }

    Task HandOverRebuildProgress(IEventSequence sequence, ConstraintIndexRebuildRunId runId, ConstraintName[] names, RebuildProgress progress, bool keysUnavailable)
    {
        var outcome = !progress.WroteAnything ? ConstraintIndexRebuildOutcome.NothingWritten : new(true, progress.ProcessedThrough);

        // A key outage before confirmed progress leaves historical claims missing, also when nothing was written:
        // a scoped index is not cleared before its first event is read. Handing over would accept appends without them.
        // The missed-handoff check ends the failed run instead, and starts catch-up with refusal still in place.
        return keysUnavailable && outcome.ProcessedThrough is null
            ? Task.CompletedTask
            : ReportRebuilt(sequence, runId, names, outcome);
    }

    async Task ReportRebuilt(IEventSequence sequence, ConstraintIndexRebuildRunId runId, ConstraintName[] names, ConstraintIndexRebuildOutcome outcome)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await sequence.ConstraintIndexRebuilt(runId, names, outcome);
                return;
            }
            catch (Exception error)
            {
                if (attempt == 4)
                {
                    logger.ConstraintIndexRebuildHandoffFailed(error);
                    throw;
                }
                await Task.Delay(TimeSpan.FromSeconds(1 << attempt), CancellationToken.None);
            }
        }
    }

    sealed record RebuildTracking(
        UniqueConstraintDefinition[] Definitions,
        Dictionary<ConstraintName, HashSet<(EventSourceId EventSourceId, string ScopeKey)>> Seen,
        Dictionary<ConstraintName, UniqueConstraintValidator> Validators,
        IUniqueConstraintsStorage Storage,
        RebuildProgress Progress);
}
