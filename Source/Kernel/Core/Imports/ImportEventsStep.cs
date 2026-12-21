// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Monads;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Imports;

/// <summary>
/// Represents the step that validates an import as a whole and then commits it, chunk by chunk, in staging order.
/// </summary>
/// <param name="state"><see cref="IPersistentState{TState}"/> for the step.</param>
/// <param name="throttle">The <see cref="IJobStepThrottle"/>.</param>
/// <param name="storage">The <see cref="IStorage"/> holding the staged chunks.</param>
/// <param name="grainFactory">The thread-safe grain factory for the off-activation job worker.</param>
/// <param name="options">The <see cref="ChronicleOptions"/>.</param>
/// <param name="logger">The logger.</param>
/// <param name="environment">The kernel's host environment.</param>
/// <param name="entitlements">The local grant snapshot, if available.</param>
/// <remarks>
/// Validation holds no lock: it runs chunk by chunk on the event sequence, which keeps the import's claims between
/// calls. The commit appends a chunk at a time and records each settled chunk on the import before the next, which is
/// the checkpoint a resumed step continues from. A chunk interrupted before its checkpoint is committed again, and the
/// event sequence recognizes the events of it that are already in the log, so nothing is appended twice.
/// </remarks>
public class ImportEventsStep(
    [PersistentState(nameof(ImportEventsStepState), Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps)]
    IPersistentState<ImportEventsStepState> state,
    IJobStepThrottle throttle,
    IStorage storage,
    IGrainFactory grainFactory,
    IOptions<ChronicleOptions> options,
    ILogger<ImportEventsStep> logger,
    IHostEnvironment environment,
    IStoreEntitlementsCache? entitlements = null) : JobStep<ImportEventsRequest, object, ImportEventsStepState>(state, throttle, logger), IImportEventsStep
{
    const int MaxAttempts = 10;

    /// <inheritdoc/>
    protected override Task<Result<PrepareJobStepError>> PrepareStep(ImportEventsRequest request) =>
        Task.FromResult(Result.Success<PrepareJobStepError>());

    /// <inheritdoc/>
    protected override ValueTask InitializeState(ImportEventsRequest request)
    {
        State.ImportId = request.ImportId;
        State.Caller = request.Caller;
        State.Admission = request.Admission;
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    protected override ValueTask<object?> CreateCancelledResultFromCurrentState(ImportEventsStepState currentState) => ValueTask.FromResult<object?>(null);

    /// <inheritdoc/>
    protected override async Task<Catch<JobStepResult>> PerformStep(ImportEventsStepState currentState, CancellationToken cancellationToken)
    {
        try
        {
            this.GetPrimaryKey(out var key);
            var jobStepKey = (JobStepKey)key!;
            var importKey = new ImportKey(jobStepKey.Scope, jobStepKey.Namespace, currentState.ImportId);
            var eventStore = storage.GetEventStore(importKey.EventStore).GetNamespace(importKey.Namespace);
            var gateDirectory = options.Value.Imports.CommitGateDirectory;
            var work = new ImportCommitWork(
                importKey,
                grainFactory.GetGrain<IImport>(importKey),
                eventStore.Imports,
                eventSequenceId => grainFactory.GetEventSequence(eventSequenceId, importKey.EventStore, importKey.Namespace),
                options.Value.Imports.CommitChunkSize,
                MaxAttempts)
            {
                MayAppend = () => ImportAppendAuthorization.Permits(options.Value.Authentication, importKey, currentState, entitlements),
                Recover = (sequence, searchFrom, indexes, token) => Recover(importKey, sequence, (searchFrom, indexes), token),
                AfterChunk = !string.IsNullOrEmpty(gateDirectory) && environment.IsDevelopment()
                    ? (_, token) => ImportCommitGate.WhileHeld(gateDirectory, token)
                    : null
            };
            await work.Run(cancellationToken);
            return JobStepResult.Succeeded(null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopped, not failed: the job stays resumable and the commit continues from the import's checkpoint.
            return JobStepResult.Failed(PerformJobStepError.CancelledWithNoResult());
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    async Task<Dictionary<long, AppendedEvent>> Recover(ImportKey key, EventSequenceId sequence, (EventSequenceNumber From, HashSet<long> Indexes) range, CancellationToken cancellationToken)
    {
        var sequenceStorage = storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).GetEventSequence(sequence);
        var recovered = await EventSequence.FindCommittedImportEvents(sequenceStorage, key.ImportId, range.From, range.Indexes, cancellationToken: cancellationToken);
        if (recovered.Count > 0)
        {
            var queues = grainFactory.GetGrain<IAppendedEventsQueues>(new EventSequenceKey(sequence, key.EventStore, key.Namespace));
            await queues.SpillMatchingToCatchup(recovered.Values);
        }

        return recovered;
    }
}
