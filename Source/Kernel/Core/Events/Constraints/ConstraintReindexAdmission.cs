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

    /// <summary>
    /// How often to look while only stopped jobs, or jobs being removed, hold the constraints. They can stay for days.
    /// </summary>
    /// <remarks>
    /// Keep this well below the collection age of the activation, which is 15 minutes unless configured. The requests that
    /// wait are only in memory, and it is this timer that keeps the activation, and with it the requests, alive.
    /// </remarks>
    static readonly TimeSpan _heldPollInterval = TimeSpan.FromMinutes(3);
    ConstraintReindexAdmissionCoordinator _coordinator = null!;
    IGrainTimer? _timer;
    TimeSpan _armedInterval;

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
    public async Task<Result<ConstraintReindexAdmitted, string>> Admit(ReindexConstraintsRequest request)
    {
        try
        {
            return await _coordinator.Admit(request);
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

        var interval = _coordinator.IsWaitingOnlyForJobsThatCannotFinish ? _heldPollInterval : _pollInterval;
        if (_timer is not null)
        {
            // Changing a timer restarts it, so repeated requests with the same interval must leave it alone.
            if (interval != _armedInterval)
            {
                _armedInterval = interval;
                _timer.Change(interval, interval);
            }

            return;
        }

        // Covers jobs that end without reporting it, such as removed jobs and jobs that failed to prepare.
        _armedInterval = interval;
        _timer = this.RegisterGrainTimer(
            async _ =>
            {
                await _coordinator.Poll();
                ArmOrDisarmPoll();
            },
            new GrainTimerCreationOptions { DueTime = interval, Period = interval, KeepAlive = true });
    }
}
