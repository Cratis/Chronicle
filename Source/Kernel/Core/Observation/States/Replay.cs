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
    /// Gets or sets the <see cref="JobId"/> of the job whose report ended the replay since this state was last entered, once that is stored.
    /// Returns <see cref="JobId.NotSet"/> until then.
    /// </summary>
    /// <remarks>
    /// A job sends its report again when the answer to it is lost. The observer can have handled live events since, so applying
    /// the report once more would move it back. A job can be resumed for a later replay, and entering that replay clears this.
    /// </remarks>
    internal JobId CompletedJobId { get; set; } = JobId.NotSet;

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

    /// <summary>
    /// Gets or sets the one-use listing the watchdog verified before routing this waiting request back into Replay.
    /// </summary>
    internal (ulong Epoch, IImmutableList<JobState> Jobs)? CheckedWaitingJobs { get; set; }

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
        CompletedJobId = JobId.NotSet;
        StartRefusal = null;
        FoundReplayForDefinitionChange = false;
        _startedReplayJob = false;

        using var scope = logger.BeginReplayScope(state.Identifier, observerKey);
        logger.Entering();

        var observer = StateMachine as Observer;
        var waiting = ObserverJobScope.HasRequestedReplayWaiting(state);
        var epoch = waiting ? state.ObserverWideClaim!.Epoch.Value : (ulong?)null;
        IImmutableList<JobState>? knownJobs = null;
        Action<JobId>? onJobStartAttempt = null;
        if (waiting && observer is null) return state;
        if (waiting && observer is not null)
        {
            (knownJobs, onJobStartAttempt) = await CheckWaitingJobs(observer, epoch!.Value);
            if (knownJobs is null) return observer.KeepCurrentReplayRequest();
        }

        try
        {
            if (observer is not null && !await observer.TryPersistClearedReplayConclusion(waiting))
            {
                return observer.HasRequestedReplayWaiting
                    ? observer.KeepCurrentReplayRequest()
                    : observer.CurrentObserverState with { IsReplaying = true };
            }

            (LastStartedJobId, epoch) = await StartOrResumeReplayJob(state, knownJobs, epoch, onJobStartAttempt);
        }
        catch (GenerationInitializationReplayNotSupported refusal)
        {
            // Nothing was started and nothing was reset: the observer settles the refusal after entering this state.
            if (observer?.HasRequestedReplayWaiting != true || (waiting && observer.StartableWaitingReplayEpoch == epoch))
            {
                StartRefusal = refusal;
            }

            return observer?.HasRequestedReplayWaiting == true
                ? observer.KeepCurrentReplayRequest()
                : state with { LastConcludedReplayJob = observer is null ? state.LastConcludedReplayJob : observer.CurrentObserverState.LastConcludedReplayJob };
        }
        catch (Exception exception) when (waiting && observer is not null)
        {
            logger.CouldNotStartWaitingReplay(exception);
            return observer.KeepCurrentReplayRequest();
        }
        catch
        {
            (StateMachine as Observer)?.ReplayStartFailed();
            throw;
        }

        if (!waiting && observer?.HasRequestedReplayWaiting == true)
        {
            LastStartedJobId = JobId.NotSet;
            return observer.KeepCurrentReplayRequest();
        }

        if (waiting && observer is not null)
        {
            if (observer.StartableWaitingReplayEpoch != epoch || LastStartedJobId == JobId.NotSet)
            {
                LastStartedJobId = JobId.NotSet;
                return observer.KeepCurrentReplayRequest();
            }

            observer.RequestedReplayRunsAs(LastStartedJobId, epoch!.Value);
        }

        if (_startedReplayJob && LastStartedJobId != JobId.NotSet) observer?.ClearCatchUpSkips();

        await RemoveHandledCounts(state.Identifier);

        // A job already replaying the observer goes on from where it is, so what it reported and is not stored yet still counts.
        var continuesReplay = state.IsReplaying && !_startedReplayJob;
        (StateMachine as Observer)?.ForgetCountsNotStored(keepPending: continuesReplay);

        return state with
        {
            IsReplaying = true,
            LastConcludedReplayJob = observer?.CurrentObserverState.LastConcludedReplayJob,
            HandledEventCount = EventCount.Zero,
            HandledEventCountPerEventType = ImmutableDictionary<EventTypeId, EventCount>.Empty
        };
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

    async Task<(IImmutableList<JobState>? Jobs, Action<JobId>? OnJobStartAttempt)> CheckWaitingJobs(Observer observer, ulong epoch)
    {
        if (observer.StartableWaitingReplayEpoch != epoch) return (null, null);
        var checkedJobs = CheckedWaitingJobs is { } listing && listing.Epoch == epoch ? listing.Jobs : null;
        CheckedWaitingJobs = null;
        var knownJobs = checkedJobs ?? await observer.ReadJobsForWaitingReplay();
        if (observer.StartableWaitingReplayEpoch != epoch || knownJobs is null) return (null, null);

        var now = DateTimeOffset.UtcNow;
        var blockers = knownJobs.Where(job => Observation.Observer.BlocksWaitingReplay(job, epoch, now)).ToArray();
        if (blockers.Length != 0)
        {
            observer.RecordWaitingReplayBlockers(epoch, blockers);
            return (null, null);
        }

        return (knownJobs, checkedJobs is null ? null : observer.RecordWaitingReplayStartAttempt);
    }

    async Task<(JobId Job, ulong? Epoch)> StartOrResumeReplayJob(
        ObserverState state,
        IImmutableList<JobState>? knownJobs,
        ulong? waitingEpoch,
        Action<JobId>? onJobStartAttempt)
    {
        await Observer.GetSubscription();

        var changeId = DefinitionChangeId;
        var request = new ReplayObserverRequest(observerKey, definitionState.State.Type, definitionState.State.EventTypes)
        {
            ReaderScope = ObserverReaderScope.For(state.SubscribesToAllEvents, definitionState.State.EventTypes),
            DefinitionChangeId = changeId
        };
        var claims = StateMachine as IObserverOwnershipClaims;
        var observer = StateMachine as Observer;

        // Granted and persisted before the job starts, so admission finds the claim the job is stamped with.
        Func<ReplayObserverRequest, Task<ReplayObserverRequest>>? stampBeforeStart = claims is null
            ? null
            : async toStart => observer?.HasRequestedReplayWaiting == true
                ? toStart
                : toStart with { OwnershipEpoch = await claims.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverReplay, EventSequenceNumber.First) };
        var expectedEpoch = waitingEpoch;
        if (waitingEpoch is not null)
        {
            stampBeforeStart = async toStart =>
            {
                if (observer!.StartableWaitingReplayEpoch != expectedEpoch)
                {
                    return toStart;
                }

                // Fence any late report from a job that ran under the waiting claim and was removed. Only a new job
                // needs a fresh epoch: a job adopted from storage keeps the persisted epoch that identified it.
                expectedEpoch = await claims!.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverReplay, EventSequenceNumber.First);
                return toStart with { OwnershipEpoch = expectedEpoch };
            };
        }

        Func<bool> canStart = waitingEpoch is null
            ? () => observer?.HasRequestedReplayWaiting != true
            : () => expectedEpoch is not null && observer?.StartableWaitingReplayEpoch == expectedEpoch;

        IReadOnlyDictionary<Key, Guid?>? coveredStarts = null;
        var replayJobId = await jobsManager.StartOrResumeObserverJobReportingDrops<IReplayObserver, ReplayObserverRequest>(
            logger,
            () => request,
            requestPredicate: replay => waitingEpoch is { } epoch
                ? replay.OwnershipEpoch == epoch
                : changeId is null || replay.DefinitionChangeId == changeId,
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
                await EnsureReplayStartAllowed(onJobStartAttempt, canStart);
                coveredStarts = observer?.CaptureRetryStartsForReplay();
                logger.StartReplayJob();
                _startedReplayJob = true;
            },
            null,
            null,
            0,
            null,
            stampBeforeStart,
            claims is null ? null : claims.IsObsolete,
            canStart: canStart,
            knownJobs: knownJobs,
            onJobStartAttempt: onJobStartAttempt);
        if (coveredStarts is not null && (waitingEpoch is null || observer!.StartableWaitingReplayEpoch == expectedEpoch))
        {
            observer!.RecordFullReplayRetryStarts(replayJobId, coveredStarts);
        }

        return (replayJobId, expectedEpoch);
    }

    async Task EnsureReplayStartAllowed(Action<JobId>? onJobStartAttempt, Func<bool> canStart)
    {
        try
        {
            await GenerationInitializationReplay.EnsureStartAllowed(storage, observerKey, definitionState.State.Type);
        }
        catch (GenerationInitializationReplayNotSupported) when (onJobStartAttempt is not null && canStart())
        {
            // This refusal ends the attempt before the job manager is called.
            onJobStartAttempt(JobId.NotSet);
            throw;
        }
    }
}
