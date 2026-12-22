// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Decides whether an interrupted replay can resume or must start in a new job.
/// </content>
public partial class ReplayObserver
{
    const string RestartInterruptedReplay = "The replay was interrupted before any step started. The observer can start a new replay.";

    static readonly TimeSpan _heldWarningInterval = TimeSpan.FromHours(1);
    DateTimeOffset? _lastHeldWarning;

    async Task<bool> CheckRecovery()
    {
        if (!ObserverService.RebuildsReadModel(State.ObserverDetails))
        {
            return true;
        }

        if (await AllStepsAreStillPrepared())
        {
            await GenerationInitializationReplay.EnsureStartAllowed(storage, Request.ObserverKey, Request.ObserverType);
            await FailInterruptedReplay();
            return false;
        }

        await EnsureUsableReplayContext();
        return true;
    }

    async Task<bool> AllStepsAreStillPrepared()
    {
        if (State.Status is not (JobStatus.StartingSteps or JobStatus.Stopped) ||
            State.StatusChanges.Any(change => change.Status == JobStatus.Running))
        {
            return false;
        }

        var plan = State.StepPlan;
        if (State.HasStoredStepPlan)
        {
            if (plan is not null || State.StoredStepPlanIncarnation is not { } incarnation || Storage.StepPlans is not { } plans)
            {
                return false;
            }

            var storedPlan = await plans.GetForJob(JobId, incarnation);
            storedPlan.RethrowError();
            plan = storedPlan.AsT0;
        }

        if (plan is not { Count: > 0 })
        {
            return false;
        }

        var pending = plan.Select(step => step.Id).ToHashSet();
        if (pending.Count != plan.Count)
        {
            return false;
        }

        var storedSteps = await Storage.JobSteps.GetForJob(JobId);
        storedSteps.RethrowError();
        foreach (var step in storedSteps.AsT0)
        {
            if (step.Id.JobId != JobId || !pending.Remove(step.Id.JobStepId) || !step.IsPrepared ||
                step.Status != JobStepStatus.Unknown || step.StatusChanges.Any(change => change.Status != JobStepStatus.Unknown))
            {
                return false;
            }
        }

        return pending.Count == 0;
    }

    async Task FailInterruptedReplay()
    {
        var previous = State.Status;
        State.Status = JobStatus.Failed;
        State.StatusChanges.Add(new()
        {
            Status = JobStatus.Failed,
            Occurred = DateTimeOffset.UtcNow,
            ExceptionMessages = [RestartInterruptedReplay]
        });
        try
        {
            await WriteStateAsync();
        }
        catch
        {
            State.StatusChanges.RemoveAt(State.StatusChanges.Count - 1);
            State.Status = previous;
            throw;
        }
    }

    async Task EnsureUsableReplayContext()
    {
        var key = Request.ObserverKey;
        try
        {
            var store = storage.GetEventStore(key.EventStore);
            ReadModelIdentifier? model = null;
            switch (Request.ObserverType)
            {
                case ObserverType.Projection when await store.Projections.Has(key.ObserverId.Value):
                    model = (await store.Projections.Get(key.ObserverId.Value)).ReadModel;
                    break;
                case ObserverType.Reducer when await store.Reducers.Has(key.ObserverId.Value):
                    model = (await store.Reducers.Get(key.ObserverId.Value)).ReadModel;
                    break;
            }

            // No registered handler target is equivalent to CannotHandle, not a missing context for a known model.
            if (model is null)
            {
                return;
            }

            var result = await store.GetNamespace(key.Namespace).ReplayContexts.TryGet(model);
            if (!result.TryGetResult(out var context) || (context.ReplayJobId is Guid owner && owner != JobId.Value))
            {
                throw new ReplayResumeHeld();
            }
        }
        catch (Exception exception) when (exception is not (ReplayResumeHeld or OperationCanceledException))
        {
            throw new ReplayResumeHeld(exception);
        }
    }

    void WarnReplayHeld(Exception exception)
    {
        // The observer retries a held job about once a minute. The first hold is what an operator needs to see.
        var now = DateTimeOffset.UtcNow;
        if (now - _lastHeldWarning < _heldWarningInterval)
        {
            return;
        }

        _lastHeldWarning = now;
        var key = Request.ObserverKey;
        logger.ReplayResumeHeld(JobId, key.ObserverId, key.EventStore, key.Namespace, exception);
    }
}
