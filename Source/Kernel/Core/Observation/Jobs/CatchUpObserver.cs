// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents a job for catching up an observer.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ReplayObserver"/> class.
/// </remarks>
/// <param name="catchupServiceClient"><see cref="IObserverServiceClient"/>.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing underlying storage.</param>
/// <param name="jsonSerializerOptions">The serializer options used for JSON serialization.</param>
/// <param name="logger">The logger.</param>
/// <param name="jobGauges">The <see cref="IObserverJobGauges"/> the job reports its progress to.</param>
public class CatchUpObserver(
    IObserverServiceClient catchupServiceClient,
    IStorage storage,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<CatchUpObserver> logger,
    IObserverJobGauges? jobGauges = null) : Job<CatchUpObserverRequest, JobStateWithLastHandledEvent>, ICatchUpObserver
{
    /// <summary>
    /// The number of times the observer is told that the catch-up concluded before it is left to the observer's watchdog.
    /// </summary>
    internal const int MaximumNotificationAttempts = 5;

    readonly ObserverJobGaugeReporter _gauge = new(jobGauges, ObserverJobGaugeType.CatchUp);

    /// <summary>
    /// Gets the ongoing report to the observer that the catch-up concluded.
    /// </summary>
    internal Task CompletionNotification { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Gets or sets how long to wait before reporting to the observer again after it did not take the report.
    /// </summary>
    internal TimeSpan NotificationRetryDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <inheritdoc/>
    /// <remarks>
    /// Catching up is reached through Subscribe, and behind Subscribe sits the client's registration call with a
    /// response timeout on it. Enumerating the observer's event sources and bringing up their steps must therefore
    /// not be billed to that call.
    /// </remarks>
    protected override bool StartStepsInBackground => true;

    /// <inheritdoc/>
    public override Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        _gauge.Release();
        return base.OnDeactivateAsync(reason, cancellationToken);
    }

    /// <inheritdoc/>
    protected override async Task OnBeforeStartingJobSteps()
    {
        await catchupServiceClient.BeginCatchupFor(State.ObserverDetails);
        _gauge.Report(JobId, Request.ObserverKey, State.Progress);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The resumed steps deliver to their partitions again, so the partitions are registered as catching up before any of
    /// them runs. The observer may have released them while the job was not running - a reactivation routes it, and routing
    /// releases holds it cannot attribute - and live delivery, a partition replay or a retry would otherwise be admitted
    /// beside the resumed steps. Registering is idempotent: a partition still held stays held.
    /// </remarks>
    protected override async Task OnBeforeResumingJobSteps()
    {
        var jobSteps = storage.GetEventStore(JobKey.Scope).GetNamespace(JobKey.Namespace).JobSteps;
        await RegisterScope(await CatchUpDeliveryScope.Read(jobSteps, JobId));
        await catchupServiceClient.ResumeCatchupFor(State.ObserverDetails);
        _gauge.Report(JobId, Request.ObserverKey, State.Progress);
    }

    /// <inheritdoc/>
    protected override Task OnFailedToPrepare()
    {
        JobFailures.FailedToPrepare(ServiceProvider, "catch_up");
        return base.OnFailedToPrepare();
    }

    /// <inheritdoc/>
    protected override async Task OnAllStepsCompleted()
    {
        JobFailures.Completed(ServiceProvider, "catch_up", State.Progress);
        _gauge.Release();
        using var scope = logger.BeginJobScope(JobId, JobKey);

        // A finalization that fails — a final flush whose outcome is unknown — throws and fails the job, so the
        // observer is not moved past events whose writes may have been lost. It stays catching up, and the
        // observer's watchdog starts a new catch-up once it sees no live catch-up job.
        await catchupServiceClient.EndCatchupFor(State.ObserverDetails);

        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);

        // Fire-and-forget to avoid a reentrancy deadlock when OnAllStepsCompleted is called from
        // inside job.Start() (e.g. the 0-step case). The Observer grain may still be executing
        // CatchUp(), so CaughtUp() would be queued and deadlock. Returning first lets the Observer
        // grain become free to process CaughtUp().
        // Only a catch-up whose every step completed may move the observer past events it read but did not
        // handle; a step that stopped early can leave events behind the furthest point another step reached.
        // The position is read once, so every attempt reports the same and the observer can recognize a repeat.
        var lastHandled = State.LastHandledEventSequenceNumber;
        var lastScanned = AllStepsCompletedSuccessfully ? State.LastScannedEventSequenceNumber : EventSequenceNumber.Unavailable;
        CompletionNotification = ReportUntilTaken(() => observer.CaughtUp(JobId, lastHandled, lastScanned));

        if (!AllStepsCompletedSuccessfully)
        {
            if (State.LastHandledEventSequenceNumber.IsActualValue)
            {
                logger.NotAllEventsWereHandled(nameof(CatchUpObserver), State.LastHandledEventSequenceNumber);
            }
            else
            {
                logger.NoEventsWereHandled(nameof(CatchUpObserver));
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A step that timed out is run again - the callee was too busy, which says nothing about the events - and the
    /// partition is reported as failed only when the attempts are used up.
    /// </remarks>
    protected override bool ShouldRetryStep(JobStepId stepId, JobStepResult result, int attempt) =>
        TransientTimeouts.ShouldRetry(result, attempt, jsonSerializerOptions);

    /// <inheritdoc/>
    protected override async Task OnStepCompletedOrStopped(JobStepId jobStepId, JobStepResult result)
    {
        await TransientTimeouts.ReportPartitionFailedWhenAttemptsAreExhausted(GrainFactory.GetGrain<IObserver>(Request.ObserverKey), result, jsonSerializerOptions, logger);
        State.HandleResult(result, jsonSerializerOptions);
        _gauge.Update(State.Progress);
    }

    /// <inheritdoc/>
    protected override Task OnStopped()
    {
        _gauge.Release();
        return base.OnStopped();
    }

    /// <summary>
    /// Reports to the observer until it takes the report, the attempts are used up, or the job or the silo is going away.
    /// </summary>
    /// <param name="report">The call that reports.</param>
    /// <returns>Awaitable task that never fails.</returns>
    /// <remarks>
    /// A completed job deactivates right away, so a deactivation does not end the attempts.
    /// </remarks>
    async Task ReportUntilTaken(Func<Task> report)
    {
        var stopping = ServiceProvider.GetService<IHostApplicationLifetime>()?.ApplicationStopping ?? CancellationToken.None;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await report();
                return;
            }
            catch (Exception exception)
            {
                logger.CatchUpCompletionNotificationFailed(exception, attempt, MaximumNotificationAttempts);
            }

            if (attempt >= MaximumNotificationAttempts || State.Status == JobStatus.Removing) return;

            try
            {
                await Task.Delay(NotificationRetryDelay, stopping);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (State.Status == JobStatus.Removing) return;
        }
    }

    /// <inheritdoc/>
    protected override JobDetails GetJobDetails() => $"{Request.ObserverKey.ObserverId}";

    /// <inheritdoc/>
    protected override Task<bool> CanResume()
    {
        // A job without a request was never persisted, or has been removed since it was found; there is nothing to resume.
        if (State.Request is null)
        {
            return Task.FromResult(false);
        }

        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        return observer.IsSubscribed();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A projection catches up through a single step that walks the sequence in global order, the same way
    /// <see cref="ReplayObserver"/> already replays one. A step per event source buys a projection no throughput:
    /// one that joins, re-keys or builds a child collection collapses every event source onto a single subscriber
    /// activation, so the steps queue up behind each other anyway - while each of them costs a grain activation,
    /// a prepare and a start, every one of them a storage write. Against a store with tens of thousands of event
    /// sources that burst runs inside the caller's call: Subscribe waits for it, and the client's registration
    /// call waits for Subscribe, until it exceeds its response timeout and takes host startup down with it.
    /// </remarks>
    protected override async Task<IImmutableList<JobStepDetails>> PrepareSteps(CatchUpObserverRequest request)
    {
        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        var walkingEveryPartition = request.ObserverType == ObserverType.Projection || (await observer.GetSubscription()).CatchesUpInOneSweep;
        if (walkingEveryPartition)
        {
            await RegisterScope(new([], true), preparingSteps: true);
            return CreateStepsFor(request, [], true);
        }

        var (keysToCatchUp, keysEnumerated, failedKeysSkipped, readerScope) = await KeysToCatchUp(observer, request);
        var steps = CreateStepsFor(request, keysToCatchUp, false);
        if (steps.Count == 0)
        {
            // The job logs its own "no job steps to start" with no observer in its scope, so say which observer it was.
            using var observerScope = logger.BeginObserverKeyScope(request.ObserverKey);
            logger.CatchUpPreparedNoSteps(
                keysEnumerated,
                failedKeysSkipped,
                readerScope.EventTypes.Count,
                JobKey.Scope,
                JobKey.Namespace,
                request.ObserverKey.EventSequenceId,
                request.FromEventSequenceNumber,
                request.ReaderScope is null,
                readerScope.IsWildcard,
                string.Join(", ", readerScope.EventTypes));
        }

        await RegisterScope(new(keysToCatchUp, false), preparingSteps: true);
        return steps;
    }

    async Task RegisterScope(CatchUpDeliveryScope scope, bool preparingSteps = false)
    {
        var observer = GrainFactory.GetGrain<IObserver>(Request.ObserverKey);
        if (!await observer.RegisterCatchingUpPartitions(JobId, Request.OwnershipEpoch, scope.Partitions, scope.WalkingEveryPartition, preparingSteps))
        {
            throw new InvalidOperationException("The catch-up job no longer owns the observer's delivery scope.");
        }
    }

    async Task<(List<Key> Keys, int Enumerated, int FailedSkipped, ObserverReaderScope ReaderScope)> KeysToCatchUp(IObserver observer, CatchUpObserverRequest request)
    {
        var failedPartitions = await observer.GetFailedPartitionKeys();
        var failedPartitionSet = failedPartitions.ToHashSet();

        var eventStoreStorage = storage.GetEventStore(JobKey.Scope);
        var observerKeyIndexes = eventStoreStorage.GetNamespace(JobKey.Namespace).ObserverKeyIndexes;

        // Legacy key enumeration used the stored definition at preparation time, not the request's types.
        var readerScope = request.ReaderScope ?? ObserverReaderScope.For(
            false,
            (await eventStoreStorage.Observers.Get(request.ObserverKey.ObserverId)).EventTypes);

        // Legacy requests (no scope) keep enumerating with the stored definition. The steps filter by the request's event types, so a carried scope narrower than them would leave out the keys of the other types.
        var missingTypes = request.ReaderScope is null || readerScope.IsWildcard ? [] : request.EventTypes.Where(_ => !readerScope.EventTypes.Contains(_)).Distinct().ToArray();
        if (missingTypes.Length > 0)
        {
            using var observerScope = logger.BeginObserverKeyScope(request.ObserverKey);
            logger.CatchUpScopeNarrowerThanRequest(string.Join(", ", readerScope.EventTypes), string.Join(", ", missingTypes));
            readerScope = ObserverReaderScope.Explicit([.. readerScope.EventTypes, .. missingTypes]);
        }

        var index = await observerKeyIndexes.GetFor(request.ObserverKey, readerScope);
        var keys = index.GetKeys(request.FromEventSequenceNumber);

        var keysToCatchUp = new List<Key>();
        var keysEnumerated = 0;
        var failedKeysSkipped = 0;
        await foreach (var key in keys)
        {
            keysEnumerated++;
            if (failedPartitionSet.Contains(key))
            {
                failedKeysSkipped++;
                continue;
            }

            keysToCatchUp.Add(key);
        }

        return (keysToCatchUp, keysEnumerated, failedKeysSkipped, readerScope);
    }

    ImmutableList<JobStepDetails> CreateStepsFor(CatchUpObserverRequest request, IEnumerable<Key> keys, bool catchesUpInOneSweep)
    {
        // An observer that takes pages spanning partitions is caught up in one walk, like a projection, so its pages are filled.
        // So is one served by a single activation for the whole observer: a step for each of its event sources would do the same work
        // through that one activation, at a cost in memory and storage that grows with the number of event sources.
        if (request.ObserverType == ObserverType.Projection || catchesUpInOneSweep)
        {
            return
            [
                CreateStep<IHandleEventsForObserver>(
                    new HandleEventsForObserverArguments(
                        request.ObserverKey,
                        request.ObserverType,
                        request.FromEventSequenceNumber,
                        EventSequenceNumber.Max,
                        EventObservationState.None,
                        request.EventTypes)
                    {
                        SkipFailedPartitions = true,
                        ReaderScope = request.ReaderScope
                    })
            ];
        }

        return keys
            .Select(key => CreateStep<IHandleEventsForPartition>(
                new HandleEventsForPartitionArguments(
                    request.ObserverKey,
                    request.ObserverType,
                    key,
                    request.FromEventSequenceNumber,
                    EventSequenceNumber.Max,
                    EventObservationState.None,
                    request.EventTypes)
                {
                    ReaderScope = request.ReaderScope
                }))
            .ToImmutableList();
    }
}
