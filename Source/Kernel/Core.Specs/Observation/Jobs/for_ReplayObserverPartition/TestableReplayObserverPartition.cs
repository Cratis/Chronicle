// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition;

/// <summary>
/// Exposes the partition replay completion hook for specifications.
/// </summary>
/// <param name="replayStateServiceClient">The replay state service client.</param>
/// <param name="storage">The storage.</param>
/// <param name="jsonSerializerOptions">The serializer options.</param>
/// <param name="logger">The logger.</param>
public class TestableReplayObserverPartition(
    IObserverServiceClient replayStateServiceClient,
    Cratis.Chronicle.Storage.IStorage storage,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<ReplayObserverPartition> logger)
    : ReplayObserverPartition(replayStateServiceClient, storage, jsonSerializerOptions, logger), IGrainType
{
    /// <inheritdoc/>
    public Type GrainType => typeof(IReplayObserverPartition);

    /// <summary>
    /// Gets or sets a value indicating whether preparation failures are awaited by Start in the specification.
    /// </summary>
    public bool PrepareSynchronouslyForTesting { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether every write of the job state fails.
    /// </summary>
    public bool FailWritesForTesting { get; set; }

    internal Func<JobStateWithLastHandledEvent, Task>? WriteStateForTesting { get; set; }

    /// <inheritdoc/>
    protected override bool StartStepsInBackground => !PrepareSynchronouslyForTesting && base.StartStepsInBackground;

    /// <summary>
    /// Prepares partition replay steps without starting the job framework.
    /// </summary>
    /// <param name="request">The replay request.</param>
    /// <returns>The prepared steps.</returns>
    public Task<IImmutableList<JobStepDetails>> PrepareStepsForTesting(ReplayObserverPartitionRequest request) => PrepareSteps(request);

    /// <summary>
    /// Records a step's result as the job does when the step completes or stops.
    /// </summary>
    /// <param name="stepId">The step that completed.</param>
    /// <param name="result">Its result.</param>
    /// <returns>Awaitable task.</returns>
    public Task RecordStepForTesting(JobStepId stepId, JobStepResult result) => OnStepCompletedOrStopped(stepId, result);

    /// <summary>
    /// Revalidates persisted replay admission before resuming job steps.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public Task ResumeForTesting() => OnBeforeResumingJobSteps();

    /// <summary>
    /// Completes the partition replay with the state set by the specification.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public Task CompleteForTesting() => OnAllStepsCompleted();

    /// <summary>
    /// Revalidates replay admission before starting prepared job steps.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public Task StartPreparedStepsForTesting() => OnBeforeStartingJobSteps();

    /// <summary>
    /// Checks whether the persisted replay can resume.
    /// </summary>
    /// <returns>True if replay can resume.</returns>
    public Task<bool> CanResumeForTesting() => CanResume();

    /// <summary>
    /// Invokes replay cleanup after a preparation failure.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public Task FailPreparationForTesting() => OnFailedToPrepare();

    /// <inheritdoc/>
    protected override Task WriteStateAsync() =>
        FailWritesForTesting ? Task.FromException(new InvalidOperationException("injected write failure")) : WriteStateForTesting?.Invoke(State) ?? base.WriteStateAsync();
}
