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
            if (await ObserverHasRecordedTheReplay())
            {
                await FailInterruptedReplay();
            }

            return false;
        }

        await EnsureUsableReplayContext();
        return true;
    }

    /// <summary>
    /// Ensures the observer has recorded that it is replaying, which is what makes it start a new job once this one has failed.
    /// </summary>
    /// <returns>True if it has; false if the job must be left as it is until the observer has been asked to replay.</returns>
    /// <remarks>
    /// The observer records the replay only after its job has started. If it stopped in between, this job is the only trace
    /// of the replay, and failing it would lose the replay.
    /// </remarks>
    /// <exception cref="ObserverDidNotEnterReplay">The observer did not record a replay with this job.</exception>
    async Task<bool> ObserverHasRecordedTheReplay()
    {
        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        var observerState = await observer.GetState();
        if (observerState.IsReplaying)
        {
            return true;
        }

        if (State.Status == JobStatus.Stopped)
        {
            // An observer that is entering replay resumes this job from its own turn, and records the replay once the resume is refused.
            // The job is kept until then, since the entry can still fail. The next resume finds the replay recorded.
            // Not awaited: entering replay resumes this job, so its turn would wait on this one.
            if (observerState.RunningState is not (ObserverRunningState.Replaying or ObserverRunningState.Quarantined or ObserverRunningState.Disconnected) &&
                await observer.IsSubscribed())
            {
                CompletionNotification = NotifyObserverWithRetry(() => observer.Replay());
            }

            return false;
        }

        // An observer that is still entering replay records it when the entry ends. The resume is retried until then.
        var replayJobId = observerState.RunningState == ObserverRunningState.Replaying ? JobId.NotSet : await observer.Replay();
        if (replayJobId != JobId || !(await observer.GetState()).IsReplaying)
        {
            throw new ObserverDidNotEnterReplay(Request.ObserverKey, JobId, replayJobId);
        }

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
