// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.Migrations;

/// <summary>
/// Performs guarded, add-only backfill on upgraded workers.
/// </summary>
/// <param name="state">The persistent step state.</param>
/// <param name="throttle">The job step throttle.</param>
/// <param name="storage">The cluster storage.</param>
/// <param name="eventTypeMigrations">The plaintext migration engine.</param>
/// <param name="logger">The step logger.</param>
/// <param name="metadataManager">The generation-specific protection manager.</param>
/// <param name="converter">The schema-guided converter.</param>
/// <param name="hashCalculator">The protected content hash calculator.</param>
/// <param name="storageErrors">The storage failure classifier.</param>
public class BackfillEventTypeGenerationsStep(
    [PersistentState(nameof(BackfillEventTypeGenerationsStepState), Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps)]
    IPersistentState<BackfillEventTypeGenerationsStepState> state,
    IJobStepThrottle throttle,
    IStorage storage,
    IEventTypeMigrations eventTypeMigrations,
    ILogger<BackfillEventTypeGenerationsStep> logger,
    IJsonSchemaMetadataManager metadataManager,
    IExpandoObjectConverter converter,
    IEventHashCalculator hashCalculator,
    IStorageErrorClassifier storageErrors) : JobStep<BackfillEventTypeGenerationsRequest, object, BackfillEventTypeGenerationsStepState>(state, throttle, logger), IBackfillEventTypeGenerationsStep
{
    /// <inheritdoc/>
    protected override ValueTask InitializeState(BackfillEventTypeGenerationsRequest request)
    {
        State.EventTypeId = request.EventTypeId;

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    protected override ValueTask<object?> CreateCancelledResultFromCurrentState(BackfillEventTypeGenerationsStepState currentState) => ValueTask.FromResult<object?>(null);

    /// <inheritdoc/>
    protected override Task<Result<PrepareJobStepError>> PrepareStep(BackfillEventTypeGenerationsRequest request) => Task.FromResult(Result.Success<PrepareJobStepError>());

    /// <inheritdoc/>
    protected override async Task<Catch<JobStepResult>> PerformStep(BackfillEventTypeGenerationsStepState currentState, CancellationToken cancellationToken)
    {
        try
        {
            _ = this.GetPrimaryKey(out var key);
            var jobStepKey = (JobStepKey)key!;
            var eventTypeId = currentState.EventTypeId;
            var backfill = new EventTypeGenerationBackfill(
                storage,
                eventTypeMigrations,
                metadataManager,
                converter,
                hashCalculator,
                storageErrors,
                closed => RecordScanClosed(eventTypeId, closed, cancellationToken));

            return await backfill.Perform(jobStepKey.Scope, jobStepKey.Namespace, eventTypeId, logger, cancellationToken);
        }
        catch (OperationCanceledException exception) when (exception.CancellationToken == cancellationToken && cancellationToken.IsCancellationRequested)
        {
            return JobStepResult.Failed(PerformJobStepError.CancelledWithNoResult());
        }
        catch (Exception exception)
        {
            return EventTypeGenerationBackfill.ReportStopped(logger, exception, storageErrors.IsTransient(exception));
        }
    }

    async Task RecordScanClosed(EventTypeId eventTypeId, bool closed, CancellationToken cancellationToken)
    {
        async Task Record()
        {
            if (State.ScanClosed == closed)
            {
                return;
            }

            State.ScanClosed = closed;
            var written = await WriteStateAsync();
            if (written.TryGetException(out var error)) throw error;
        }

        var recorded = await TryInvokeOnActivation(Record, cancellationToken);
        if (!recorded.IsSuccess)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new GenerationBackfillScanCouldNotBeRecorded(eventTypeId);
        }
    }
}
