// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver;

/// <summary>
/// A testable subclass of <see cref="CatchUpObserver"/> that exposes the grain interface type
/// to satisfy the <c language="csharp">IFoo → Foo</c> convention expected by the testing infrastructure.
/// </summary>
/// <param name="catchupServiceClient">The <see cref="IObserverServiceClient"/> for catch-up notifications.</param>
/// <param name="storage">The <see cref="IStorage"/> for accessing key indexes.</param>
/// <param name="jsonSerializerOptions">The serializer options used for JSON serialization.</param>
/// <param name="logger">The logger.</param>
public class TestableCatchUpObserver(
    IObserverServiceClient catchupServiceClient,
    IStorage storage,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<CatchUpObserver> logger)
    : CatchUpObserver(catchupServiceClient, storage, jsonSerializerOptions, logger), IGrainType
{
    /// <summary>
    /// Gets the steps the job prepared, or <see langword="null"/> when it has not prepared any yet.
    /// </summary>
    public IImmutableList<JobStepDetails>? PreparedSteps { get; private set; }

    /// <inheritdoc/>
    public Type GrainType => typeof(ICatchUpObserver);

    /// <summary>
    /// Invokes catch-up completion after preparing its test state.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public Task CompleteForTesting() => OnAllStepsCompleted();

    /// <summary>
    /// Records a step result for testing catch-up progress.
    /// </summary>
    /// <param name="stepId">The step that completed.</param>
    /// <param name="result">Its result.</param>
    /// <returns>Awaitable task.</returns>
    public Task RecordStepForTesting(JobStepId stepId, JobStepResult result) => OnStepCompletedOrStopped(stepId, result);

    /// <summary>
    /// Invokes the check for whether the job can be resumed.
    /// </summary>
    /// <returns>True if the job can be resumed.</returns>
    public Task<bool> CanResumeForTesting() => CanResume();

    /// <summary>Runs the pre-dispatch hook for resumed steps.</summary>
    /// <returns>Awaitable task.</returns>
    public Task ResumeStepsForTesting() => OnBeforeResumingJobSteps();

    /// <inheritdoc/>
    protected override async Task<IImmutableList<JobStepDetails>> PrepareSteps(CatchUpObserverRequest request)
    {
        PreparedSteps = await base.PrepareSteps(request);
        return PreparedSteps;
    }
}
