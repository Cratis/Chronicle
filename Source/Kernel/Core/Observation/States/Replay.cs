// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.States;

/// <summary>
/// Represents the replay state of an observer.
/// </summary>
/// <param name="observerKey">The <see cref="ObserverKey"/> for the observer.</param>
/// <param name="definitionState">The persistent state <see cref="ObserverDefinition"/> for the observer.</param>
/// <param name="jobsManager"><see cref="IJobsManager"/> for working with jobs.</param>
/// <param name="storage"><see cref="IStorage"/> for resetting the per-partition handled-event counts.</param>
/// <param name="logger">Logger for logging.</param>
public class Replay(
    ObserverKey observerKey,
    IPersistentState<ObserverDefinition> definitionState,
    IJobsManager jobsManager,
    IStorage storage,
    ILogger<Replay> logger) : BaseObserverState
{
    bool _startedReplayJob;

    /// <inheritdoc/>
    public override ObserverRunningState RunningState => ObserverRunningState.Replaying;

    /// <summary>
    /// Gets the <see cref="JobId"/> of the replay job started, resumed, or found running when this state was last entered.
    /// Returns <see cref="JobId.NotSet"/> if no replay job has been started in the current process lifetime, or if the
    /// last attempt did not get one.
    /// </summary>
    public JobId LastStartedJobId { get; private set; } = JobId.NotSet;

    /// <summary>
    /// Gets why starting a replay job was refused when this state was last entered, or null when it was not.
    /// </summary>
    /// <remarks>
    /// A refusal is only known at the job boundary, inside <see cref="OnEnter"/>, and nothing may throw out of a
    /// state's entry: the observer would be left recorded as replaying with nothing driving the replay. The observer
    /// settles a refused start once the state has been entered, through the same release a refused completion uses.
    /// </remarks>
    internal GenerationInitializationReplayNotSupported? StartRefusal { get; private set; }

    /// <summary>
    /// Gets or sets the identity of the definition change the replay is being started for, or null for an uncorrelated replay.
    /// </summary>
    /// <remarks>
    /// Set by the observer around the entry that serves a definition change, and cleared afterwards, once the observer has
    /// removed every replay job not stamped with this change. While set, only a job stamped with it is kept or resumed.
    /// </remarks>
    internal string? DefinitionChangeId { get; set; }

    /// <summary>
    /// Gets whether the last entry found a replay job already stamped with the definition change, running or resumed, rather than starting one.
    /// </summary>
    internal bool FoundReplayForDefinitionChange { get; private set; }

    /// <inheritdoc/>
    protected override IImmutableList<Type> AllowedTransitions => new[]
    {
        typeof(Routing),
        typeof(QuarantinedObserver),
        typeof(Disconnected),
        typeof(CatchingUpInFlight)
    }.ToImmutableList();

    /// <inheritdoc/>
    public override async Task<ObserverState> OnEnter(ObserverState state)
    {
        // Cleared first, so a start that throws or fails never leaves an earlier replay's job id or refusal to be reported.
        LastStartedJobId = JobId.NotSet;
        StartRefusal = null;
        FoundReplayForDefinitionChange = false;
        _startedReplayJob = false;

        using var scope = logger.BeginReplayScope(state.Identifier, observerKey);
        logger.Entering();

        if (!await EarlierReplaysAreGone(StateMachine as Observer))
        {
            return state with { IsReplaying = true };
        }

        try
        {
            LastStartedJobId = await StartOrResumeReplayJob(state);
        }
        catch (GenerationInitializationReplayNotSupported refusal)
        {
            // Nothing was started and nothing was reset: the observer releases the replay after entering this state.
            StartRefusal = refusal;
            return state;
        }

        if (LastStartedJobId != JobId.NotSet) (StateMachine as Observer)?.RequestedReplayRunsAs(LastStartedJobId);

        await RemoveHandledCounts(state.Identifier);

        // A job already replaying the observer goes on from where it is, so what it reported and is not stored yet still counts.
        var continuesReplay = state.IsReplaying && !_startedReplayJob;
        (StateMachine as Observer)?.ForgetCountsNotStored(keepPending: continuesReplay);

        return state with
        {
            IsReplaying = true,
            HandledEventCount = EventCount.Zero,
            HandledEventCountPerEventType = ImmutableDictionary<EventTypeId, EventCount>.Empty
        };
    }

    /// <summary>
    /// Stops and removes the replay jobs the requested replay does not continue.
    /// </summary>
    /// <param name="observer">The <see cref="Observer"/> the replay was requested for, or null when there is none.</param>
    /// <returns>True when the requested replay can start; false while an earlier one is left.</returns>
    /// <remarks>
    /// Stop and delete return while the steps of the job drain, so a replay started now would run beside it. The drain is
    /// not awaited: the steps report to this observer, which answers one call at a time. The request stays stored, and
    /// the watchdog enters replay again once the earlier job has gone.
    /// </remarks>
    async Task<bool> EarlierReplaysAreGone(Observer? observer)
    {
        if (observer?.HasRequestedReplayWaiting != true) return true;

        try
        {
            foreach (var job in await GetReplaysPredatingTheRequest(observer))
            {
                await jobsManager.Stop(job.Id);
                await jobsManager.Delete(job.Id);
            }

            if ((await GetReplaysPredatingTheRequest(observer)).All(job => job.Status == JobStatus.Running)) return true;
            logger.RequestedReplayWaitsForEarlierReplay();
        }
        catch (Exception exception)
        {
            logger.FailedRemovingEarlierReplay(exception);
        }

        return false;
    }

    async Task<IReadOnlyCollection<JobState>> GetReplaysPredatingTheRequest(Observer observer)
    {
        var jobs = await jobsManager.GetOutstandingJobsOf<IReplayObserver>();
        return [.. jobs.Where(job => job.Request is ReplayObserverRequest replay && replay.ObserverKey == observerKey && observer.PredatesRequestedReplay(replay))];
    }

    async Task RemoveHandledCounts(ObserverId observerId)
    {
        try
        {
            await storage
                .GetEventStore(observerKey.EventStore)
                .GetNamespace(observerKey.Namespace)
                .ObserverHandledCounts
                .RemoveAllFor(observerId);
        }
        catch (Exception exception)
        {
            // The replay job has already started. Losing the record that the observer is replaying is worse than stale counts.
            logger.FailedRemovingHandledCounts(exception);
        }
    }

    async Task<JobId> StartOrResumeReplayJob(ObserverState state)
    {
        await Observer.GetSubscription();

        var changeId = DefinitionChangeId;
        var request = new ReplayObserverRequest(observerKey, definitionState.State.Type, definitionState.State.EventTypes)
        {
            ReaderScope = ObserverReaderScope.For(state.SubscribesToAllEvents, definitionState.State.EventTypes),
            DefinitionChangeId = changeId
        };
        var claims = StateMachine as IObserverOwnershipClaims;

        // Granted and persisted before the job starts, so admission finds the claim the job is stamped with.
        Func<ReplayObserverRequest, Task<ReplayObserverRequest>>? stampBeforeStart = claims is null
            ? null
            : async toStart => toStart with { OwnershipEpoch = await claims.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverReplay, EventSequenceNumber.First) };
        var observer = StateMachine as Observer;
        IReadOnlyDictionary<Key, Guid?>? coveredStarts = null;
        var replayJobId = await jobsManager.StartOrResumeObserverJobReportingDrops<IReplayObserver, ReplayObserverRequest>(
            logger,
            () => request,
            requestPredicate: replay => (changeId is null || replay.DefinitionChangeId == changeId) && observer?.PredatesRequestedReplay(replay) != true,
            () =>
            {
                FoundReplayForDefinitionChange = changeId is not null;
                logger.FinishingExistingReplayJob();
                return Task.CompletedTask;
            },
            () =>
            {
                FoundReplayForDefinitionChange = changeId is not null;
                logger.ResumingReplayJob();
                return Task.CompletedTask;
            },
            async () =>
            {
                // The only place a replay job is created, reached after live and resumable jobs were selected: while
                // generation initialization has begun a replay may be resumed, never started. It runs before the
                // ownership claim is granted, so a refused start leaves no claim behind.
                await GenerationInitializationReplay.EnsureStartAllowed(storage, observerKey, definitionState.State.Type);
                coveredStarts = observer?.CaptureRetryStartsForReplay();
                logger.StartReplayJob();
                _startedReplayJob = true;
            },
            null,
            null,
            0,
            null,
            stampBeforeStart,
            claims is null ? null : claims.IsObsolete);
        if (coveredStarts is not null) observer!.RecordFullReplayRetryStarts(replayJobId, coveredStarts);
        return replayJobId;
    }
}
