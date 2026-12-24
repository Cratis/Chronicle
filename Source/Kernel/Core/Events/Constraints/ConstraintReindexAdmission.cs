// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents an implementation of <see cref="IConstraintReindexAdmission"/>.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for reading the stored constraint definitions and jobs.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <remarks>
/// Deliberately neither reentrant nor a stateless worker, and it holds no persisted state.
/// </remarks>
public class ConstraintReindexAdmission(IStorage storage, ILogger<ConstraintReindexAdmission> logger) : Grain, IConstraintReindexAdmission
{
    static readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(5);
    ConstraintReindexAdmissionCoordinator _coordinator = null!;
    IGrainTimer? _timer;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        var key = EventSequenceKey.Parse(this.GetPrimaryKeyString());
        _coordinator = new(
            key.EventSequenceId,
            GrainFactory.GetJobsManager(key.EventStore, key.Namespace),
            () => storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).Jobs.GetOutstandingJobsOf<IReindexConstraints>(),
            () => storage.GetEventStore(key.EventStore).Constraints.GetDefinitions(),
            logger);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<Result<JobId, string>> Request(ReindexConstraintsRequest request)
    {
        try
        {
            return await _coordinator.Request(request);
        }
        finally
        {
            ArmOrDisarmPoll();
        }
    }

    /// <inheritdoc/>
    public async Task JobEnded(JobId jobId, ReindexConstraintsRequest request)
    {
        await _coordinator.JobEnded(jobId, request);
        ArmOrDisarmPoll();
    }

    void ArmOrDisarmPoll()
    {
        if (!_coordinator.HasPending)
        {
            _timer?.Dispose();
            _timer = null;
            return;
        }

        // Covers jobs that end without reporting it, such as removed jobs and jobs that failed to prepare.
        _timer ??= this.RegisterGrainTimer(
            async _ =>
            {
                await _coordinator.Poll();
                ArmOrDisarmPoll();
            },
            new GrainTimerCreationOptions { DueTime = _pollInterval, Period = _pollInterval, KeepAlive = true });
    }
}
