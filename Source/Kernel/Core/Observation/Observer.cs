// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.StateMachines;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.DevelopmentTools;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Placement;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Observation.Webhooks.Validation;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Supervision;
using Cratis.Metrics;
using Cratis.Traces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Providers;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents an implementation of <see cref="IObserver"/>.
/// </summary>
/// <param name="observerDefinition"><see cref="IPersistentState{T}"/> for the observer definition.</param>
/// <param name="failures"><see cref="IPersistentState{T}"/> for failed partitions.</param>
/// <param name="configurationProvider">The <see cref="IConfigurationForObserverProvider"/> for getting the <see cref="Observers"/> configuration.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing storage.</param>
/// <param name="eventCompliance"><see cref="IEventCompliance"/> for decrypting PII fields in event content.</param>
/// <param name="subscriberSelector"><see cref="IObserverSubscriberSelector"/> for selecting which connected client instance to deliver to.</param>
/// <param name="webhookTargetPolicy">Policy for stored webhook targets.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
/// <param name="meter"><see cref="Meter{T}"/> for the observer.</param>
/// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
/// <param name="loggerFactory"><see cref="ILoggerFactory"/> for creating loggers.</param>
/// <param name="optionsMonitor">The webhook retry configuration.</param>
/// <param name="eventGenerationRelease">The pinned generation release boundary.</param>
/// <param name="timeProvider">The delivery fence clock.</param>
/// <param name="observerGauges">The <see cref="IObserverGauges"/> the observer reports its current state to.</param>
/// <param name="clusterReleases">The <see cref="IClusterReleases"/> that tells whether every silo of the cluster supports dormant observers.</param>
/// <param name="supervisor">The <see cref="ISiloSupervisor"/> running the watchdog and the checks after a silo departure for the observers resident on the silo.</param>
/// <param name="catchUpAdmission">The <see cref="ICatchUpAdmission"/> limiting how many catch-up jobs run at once; without one they are not limited.</param>
/// <param name="observerServiceClient">The <see cref="IObserverServiceClient"/> reaching every silo when an ownerless replay is settled; without one such a replay keeps its hold.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.ObserverState)]
[ObserverPlacement]
public partial class Observer(
    [PersistentState(nameof(ObserverDefinition), WellKnownGrainStorageProviders.ObserverDefinitions)]
    IPersistentState<ObserverDefinition> observerDefinition,
    [PersistentState(nameof(FailedPartition), WellKnownGrainStorageProviders.FailedPartitions)]
    IPersistentState<FailedPartitions> failures,
    IConfigurationForObserverProvider configurationProvider,
    IStorage storage,
    IEventCompliance eventCompliance,
    IObserverSubscriberSelector subscriberSelector,
    IWebhookTargetPolicy webhookTargetPolicy,
    ILogger<Observer> logger,
    [FromKeyedServices(WellKnown.MeterName)] IMeter<Observer> meter,
    [FromKeyedServices(WellKnown.MeterName)] IActivitySource<Observer> activitySource,
    ILoggerFactory loggerFactory,
    IOptionsMonitor<ChronicleOptions> optionsMonitor,
    IEventGenerationRelease? eventGenerationRelease = null,
    TimeProvider? timeProvider = null,
    IObserverGauges? observerGauges = null,
    IClusterReleases? clusterReleases = null,
    ISiloSupervisor? supervisor = null,
    ICatchUpAdmission? catchUpAdmission = null,
    IObserverServiceClient? observerServiceClient = null) : StateMachine<ObserverState>, IObserver, IObserverDevelopmentReset, IRemindable, IDisposable
{
    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    readonly HashSet<JobId> _concludedCatchUpJobs = [];
    ISubscriberCallTelemetry? _subscriberCallTelemetry;

    /// <summary>
    /// The catch-up job acquisition currently in flight, if any.
    /// </summary>
    /// <remarks>
    /// A job being started is not listed by the jobs manager until its start completes, so a catch-up arriving in the
    /// meantime - routing after an interleaved <see cref="CaughtUp(JobId, EventSequenceNumber)"/>, or the appended-events queue triggering one -
    /// would find no owner and start a second job over the same events. It adopts the outcome of this acquisition instead.
    /// </remarks>
    Task<JobId>? _pendingCatchUpAcquisition;

    ObserverId _observerId = ObserverId.Unspecified;
    ObserverKey _observerKey = ObserverKey.NotSet;
    string _observerKeyText = string.Empty;
    string _activationStep = string.Empty;
    TimeSpan? _responseTimeout;
    ObserverSubscription _subscription = ObserverSubscription.Unsubscribed;
    IJobsManager _jobsManager = null!;
    bool _stateWritingSuspended;
    bool _resumingQuarantine;

    /// <summary>
    /// Installation precedes job recovery. Until setup returns successfully, managers must retry rather
    /// than caching the installed subscription as established. Catch-up completion is a separate concern.
    /// </summary>
    bool _subscriptionSetupFailed;
    bool _isQuarantined;
    bool _recoverSubscriptionAfterQuarantine;
    bool _retryRecoveryAfterQuarantine;
    int _owedRecoveryAttempts;
    int _recoveryGeneration;
    int _recoveriesInProgress;

    /// <summary>
    /// Set once the observer has been removed, so nothing this activation does afterwards writes it back.
    /// </summary>
    /// <remarks>
    /// Deactivation normally flushes progress and transitions to <see cref="Disconnected"/>, both of which persist
    /// observer state. For a removed observer that would recreate the very documents the removal deleted, moments
    /// after deleting them, and leave the store looking exactly as it did before.
    /// </remarks>
    bool _removed;
    IEventSequence _eventSequence = null!;
    IAppendedEventsQueues _appendedEventsQueues = null!;
    ObserverMetrics? _metrics;
    bool _isPreparingCatchup;

    /// <summary>
    /// An observer taking pages spanning partitions catches up in one walk to the end of the log, which covers every partition,
    /// not only the ones it registered as catching up. While that walk runs, live delivery leaves every partition to it.
    /// </summary>
    bool _walkingEveryPartition;
    int _catchUpHandoversInFlight;

    /// <summary>
    /// Completes when the last catch-up handover in flight has finished routing; null while no handover is in flight.
    /// </summary>
    /// <remarks>
    /// A handover routes the observer from an interleaving <see cref="CaughtUp(JobId, EventSequenceNumber)"/> call. A transition requested while that
    /// routing is in progress is only scheduled, and routing's own choice of next state replaces it. <see cref="Replay"/>
    /// waits on this before transitioning, so its transition runs in its own turn and is never deferred or replaced.
    /// </remarks>
    TaskCompletionSource? _catchUpHandoversSettled;

    /// <summary>
    /// Counts every time catch-up ownership started moving - a handover entering or an acquisition starting.
    /// </summary>
    /// <remarks>
    /// A handover can both start and finish while the watchdog awaits its job lookup, leaving nothing in flight to
    /// see afterwards and a listing that predates the successor it started. A changed epoch is what reveals it.
    /// </remarks>
    int _catchUpOwnershipEpoch;
    int _catchupRecoveryAttempts;

    /// <summary>
    /// Counts consecutive catch-up laps that concluded without moving the observer forward.
    /// </summary>
    int _zeroWorkCatchUps;

    /// <summary>
    /// Counts the short retries scheduled in a row for catch-up laps that moved nothing while events of the observer's types wait.
    /// </summary>
    /// <remarks>
    /// Kept apart from <see cref="_zeroWorkCatchUps"/> so the backoff arithmetic is unaffected by the short retries.
    /// </remarks>
    int _shortCatchUpRetries;
    IGrainTimer? _shortCatchUpRetryTimer;

    /// <summary>
    /// The moment from which a catch-up that produced no work may be tried again, or the default value when none is backing off.
    /// </summary>
    DateTimeOffset _catchUpBackoffUntil;
    Dictionary<EventType, EventTypeSchema> _eventTypeSchemas = [];
    int _statePersistenceBatchInterval = 1;
    TimeSpan _writeCoalescingInterval = TimeSpan.Zero;
    Dictionary<Key, Dictionary<EventTypeId, EventCount>> _pendingHandledCounts = [];
    IGrainTimer? _coalescedWriteTimer;
    bool _coalescedWriteBroughtForward;
    bool _failureStateWritePending;
    Dictionary<FailedPartitionId, TimeSpan> _pendingRetryReminders = [];
    int _debouncedProgressWrites;

    /// <summary>
    /// Gets state for an in-process state transition that cannot wait for live handoff.
    /// </summary>
    internal ObserverState CurrentObserverState => State;

    /// <inheritdoc/>
    protected override Type InitialState => typeof(Routing);

    /// <summary>
    /// Gets whether the activation is quarantined, independently of reloadable stored-state snapshots.
    /// </summary>
    bool IsQuarantined => _isQuarantined;

    ObserverDefinition Definition => observerDefinition.State;

    SubscriberCallMeasurement SubscriberCallMeasurement
    {
        get
        {
            var type = Definition.Type;
            return new(_subscriberCallTelemetry, _observerKey.EventStore, type) { Subject = new(_observerKey, type) };
        }
    }

    /// <summary>
    /// Gets the <see cref="ObserverReaderScope"/> every job request and key index lookup of this observer carries.
    /// </summary>
    /// <remarks>
    /// For now this is exactly what the observer's definition and subscription mode say it reads. Decision 0010
    /// section 8 later makes an observer that is not subscribed to all events and has no event types read nothing
    /// rather than everything; until then it is mapped to <see cref="ObserverReaderScope.Wildcard"/>, which is what
    /// its readers have always done with an empty type list.
    /// </remarks>
    ObserverReaderScope ReaderScope => ObserverReaderScope.For(State.SubscribesToAllEvents, Definition.EventTypes);

    FailedPartitions Failures => failures.State;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        _subscriberCallTelemetry = SubscriberCallTelemetry.Resolve(ServiceProvider);
        try
        {
            await base.OnActivateAsync(cancellationToken);
            ActivationCheckpoint("transition", cancellationToken);
            await FinishWakeFromDormancy();
            ActivationCheckpoint("finish waking from dormancy", cancellationToken);
            await ReconcilePartitionDeferrals();
            ActivationCheckpoint("reconcile partition deferrals", cancellationToken);
            RememberHandledEventsReportsForTheResponseTimeout();
            ScheduleActivationAlertReportIfNeeded();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The runtime has stopped waiting for this activation and marked it invalid, so carrying on would only end in
            // a failure nobody observes. It ends as cancelled; record how far it got and how long it took, which is what
            // tells why the runtime gave up on it.
            logger.ActivationCancelled(_observerId, Stopwatch.GetElapsedTime(started), _activationStep, _observerKey.EventStore, _observerKey.Namespace, _observerKey.EventSequenceId);
            throw;
        }
    }

    /// <inheritdoc/>
    public override async Task OnActivation(CancellationToken cancellationToken)
    {
        _observerKey = ObserverKey.Parse(this.GetPrimaryKeyString());
        _observerKeyText = _observerKey.ToString();
        _observerId = _observerKey.ObserverId;
        State = State with { Identifier = _observerId };
        if (!await SeedRunningStateHistory()) return;
        ActivationCheckpoint("seed running state history", cancellationToken);
        SeedSuspectedSkipOwnership();
        SeedHeldBackDeliveries();

        _jobsManager = GrainFactory.GetJobsManager(_observerKey.EventStore, _observerKey.Namespace);

        await _failureReads.Read(failures.ReadStateAsync);
        ActivationCheckpoint("read failures", cancellationToken);
        await RestoreDeliveryFences();
        ActivationCheckpoint("restore delivery fences", cancellationToken);

        _eventSequence = GrainFactory.GetGrain<IEventSequence>(
            new EventSequenceKey(_observerKey.EventSequenceId, _observerKey.EventStore, _observerKey.Namespace));

        var eventSequenceKey = new EventSequenceKey(_observerKey.EventSequenceId, _observerKey.EventStore, _observerKey.Namespace);
        _appendedEventsQueues = GrainFactory.GetGrain<IAppendedEventsQueues>(eventSequenceKey);
        _metrics = meter.BeginObserverScope(_observerId, _observerKey, optionsMonitor.CurrentValue?.Telemetry.MetricNames ?? MetricNames.Legacy);

        var config = await configurationProvider.GetFor(_observerKey);
        ActivationCheckpoint("read configuration", cancellationToken);
        _statePersistenceBatchInterval = config.StatePersistenceBatchInterval < 1 ? 1 : config.StatePersistenceBatchInterval;
        _writeCoalescingInterval = TimeSpan.FromSeconds(Math.Max(config.WriteCoalescingInterval, 0));
        _watchdogIntervalSeconds = config.WatchdogInterval;
        ConfigureLagSampling(config);
        RegisterWithSupervisor(config.WatchdogInterval);
        ConfigureIdleDeactivation(config.IdleDeactivationAfter);
        ConfigureDurableSubscriptions(config.DurableSubscriptions);
        ConfigureDormancy(config);
        _dormantResumeMaxEvents = config.DormantResumeMaxEvents < 1 ? 1000 : config.DormantResumeMaxEvents;
        _unseenRemovalAfter = config.UnseenRemovalAfter > TimeSpan.Zero ? config.UnseenRemovalAfter : Observers.DefaultUnseenRemovalAfter;
        _webhookProbe = State.WebhookProbe;
        RestoreShadowClaims();
        await InitializeAlertState();
        ActivationCheckpoint("initialize alert state", cancellationToken);
        if (!KeyOwnsDefinition)
        {
            logger.ActivatedOnAnotherEventSequence(_observerId, _observerKey.EventSequenceId, Definition.EventSequenceId);
        }

        if (_observerExists)
        {
            await RestoreClaimedCatchUp();
            await DetectCursorAheadOfTail();
            ActivationCheckpoint("check cursor against tail", cancellationToken);
            await RestoreFromDurableSubscription();
        }

        ActivationCheckpoint("restore durable subscription", cancellationToken);
        PublishFailedPartitionsGauge();
    }

    /// <inheritdoc/>
    public override async Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        CancelLiveHandoff();
        DisposeOwedWakeTimer();
        try
        {
            await Deactivate(reason, cancellationToken);
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            // The runtime stops waiting for this task once the deactivation timeout cancels the token, and goes on to
            // dispose the activation. Nothing observes the outcome any more, so record it instead of leaving it unobserved.
            logger.DeactivationOutlivedItsTimeout(ex);
        }
    }

    /// <inheritdoc/>
    public Task Ensure() => Task.CompletedTask;

    /// <inheritdoc/>
    public Task CheckHealth() => Watchdog();

    /// <inheritdoc/>
    public Task VerifyLiveSubscriptionAfterDeparture() => VerifyLiveSubscription();

    /// <inheritdoc/>
    public async Task ResetForDevelopment()
    {
        if (ServiceProvider.GetService<ObserverDevelopmentResetPermission>() != ObserverDevelopmentResetPermission.Granted)
        {
            throw new DevelopmentToolsNotAvailable();
        }

        if (_removed)
        {
            return;
        }

        CancelLiveHandoff();

        // A fixture can wipe storage before this activation is drained. Disconnect live delivery,
        // but do not publish its discarded snapshot (or recreate a deleted observer).
        using (new WriteSuspension(this))
        {
            await Unsubscribe();
        }

        // DeactivateOnIdle only schedules deactivation. Seal first so late callbacks and OnDeactivateAsync cannot
        // re-persist the old cursor after the resetter wipes storage. This uses the same seal as observer removal,
        // without deleting any persisted definition here.
        _removed = true;
        ClearCatchUpSkips();
        _pendingFirstPosition = null;
        ReleaseGauge();
        DeactivateOnIdle();
    }

#pragma warning disable CA1721 // Property names should not match get methods
    /// <inheritdoc/>
    public async Task<ObserverState> GetState()
    {
        if ((_handingOffToLive ?? _liveHandoffOwed) is { } handoff)
        {
            try
            {
                await handoff.Complete.Task.WaitAsync(_liveHandoffTimeout, _clock);
            }
            catch (TimeoutException)
            {
                // The live lane sees the actual cursor and can take its existing gap recovery path.
            }
        }

        return State;
    }
#pragma warning restore CA1721 // Property namTes should not match get methods

    /// <inheritdoc/>
    public Task<ObserverInformationSnapshot> GetInformation() =>
        Task.FromResult(new ObserverInformationSnapshot(observerDefinition.State, State, _subscription.IsSubscribed, _runningStateChangedAt) { LagSample = CurrentLagSample() });

    /// <inheritdoc/>
    public Task<ObserverSubscription> GetSubscription() => Task.FromResult(_subscription);

    /// <inheritdoc/>
    public Task<bool> IsSubscribed() => Task.FromResult(_subscription.IsSubscribed);

    /// <inheritdoc/>
    public Task<bool> IsSubscriptionEstablished() => Task.FromResult(_subscription.IsSubscribed && !_subscriptionSetupFailed);

    /// <inheritdoc/>
    public Task<bool> IsPreparingCatchup() => Task.FromResult(_isPreparingCatchup);

    /// <inheritdoc/>
    public Task<bool> IsCatchUpBackedOff() => Task.FromResult(IsBackingOffCatchUp);

    /// <inheritdoc/>
    public Task<bool> HasFailedPartitions() => Task.FromResult(Failures.HasFailedPartitions);

    /// <inheritdoc/>
    public Task<bool> IsObserverQuarantined() => Task.FromResult(IsQuarantined);

    /// <inheritdoc/>
    public Task<IEnumerable<Key>> GetFailedPartitionKeys()
    {
        var leftOut = PartitionsOwedByCatchUp().Union(Failures.Partitions.Select(p => p.Partition)).Union(ReplaysLeftOutOfCatchUp()).ToArray();
        RecordCatchUpSkips(leftOut);
        var unsettled = UnsettledCatchUps().ToArray();
        RecordOwnCatchUpExclusions(unsettled);
        return Task.FromResult<IEnumerable<Key>>([.. leftOut.Union(unsettled)]);
    }

    /// <inheritdoc/>
    public async Task ClearObserverQuarantine()
    {
        ThrowIfSealed();
        await ThrowIfKeyDoesNotOwnDefinition();
        await CancelWebhookProbe();
        await AcknowledgeCursorAheadOfTail();
        if (IsQuarantined)
        {
            await ReviveFromQuarantine();
        }
        else if (_retryRecoveryAfterQuarantine && _subscription.IsSubscribed)
        {
            // The quarantine ended but recovering its subscription never reached a settled state - recovery or the
            // persistence of a transition failed, dropping the transition that would have carried it on. Clearing
            // again retries that recovery rather than doing nothing.
            await RetryRecoveryAfterQuarantine();
        }
    }

    /// <inheritdoc/>
    public async Task Remove()
    {
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);
        logger.RemovingObserver();

        ThrowIfSealed();
        await ThrowIfKeyDoesNotOwnDefinition();

        // Normal subscription calls cannot interleave this namespace-local operation. The store-wide guard
        // is only a preflight check; earlier namespaces may already be removed if this recheck fails.
        if (_subscription.IsSubscribed || State.RunningState == ObserverRunningState.Active)
        {
            throw new ObserverRemovalNotAllowed(_observerKey);
        }

        var namespaceStorage = storage.GetEventStore(_observerKey.EventStore).GetNamespace(_observerKey.Namespace);
        var recommendations = await namespaceStorage.Recommendations.GetAll();
        if (_observerExists)
        {
            await CommitRetired();
            await RequireAlertReconciliation();
        }

        // Jobs may call interleaved recovery methods while stopping. Do not hold their mutation lock here.
        var jobs = await _jobsManager.GetAllJobs();
        foreach (var job in jobs.Where(job => job.Request is IObserverJobRequest request && request.ObserverKey.ObserverId == _observerId))
        {
            await _jobsManager.Delete(job.Id);
        }

        await _alertMutationLock.WaitAsync();
        await _stateWriteLock.WaitAsync();
        try
        {
            await RemoveFailedPartitionReminders();
            await namespaceStorage.FailedPartitions.RemoveAllFor(_observerId);
            await namespaceStorage.ObserverHandledCounts.RemoveAllFor(_observerId);
            foreach (var inFlight in await namespaceStorage.InFlightEvents.GetFor(_observerId))
            {
                await namespaceStorage.InFlightEvents.Remove(_observerId, inFlight.Partition, inFlight.EventSequenceNumber);
            }

            var pruned = await Recommendations.IgnoredRecommendations.Remove(namespaceStorage.Recommendations, Recommendations.IgnoredRecommendations.ForRemovedObserver(recommendations, _observerId, _observerKey.EventSequenceId));
            if (pruned > 0)
            {
                logger.PrunedIgnoredRecommendations(pruned);
            }

            // The deletion can commit and then throw. Seal this activation before attempting it so neither
            // callbacks nor deactivation can recreate the record. Reactivation consults authoritative storage.
            _removed = true;
            ClearCatchUpSkips();
            _pendingFirstPosition = null;
            _stateWritingSuspended = true;
            ReleaseGauge();
            try
            {
                await namespaceStorage.Observers.Delete(_observerId);
                _observerExists = false;
                await UnregisterReminderNamed(AlertReminderName);
            }
            finally
            {
                DeactivateOnIdle();
            }
        }
        finally
        {
            _stateWriteLock.Release();
            _alertMutationLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task<EventTypeSet> GetEventTypes()
    {
        // An observer subscribed to all events has no fixed event type list to return - the whole
        // point is that it also covers types that did not exist when it subscribed. Resolve the full,
        // current set from storage each time rather than a snapshot captured at subscribe time.
        if (State.SubscribesToAllEvents)
        {
            var schemas = await storage.GetEventStore(_observerKey.EventStore).EventTypes.GetLatestForAllEventTypes();
            return EventTypeSet.From(schemas.Select(_ => _.Type));
        }

        return EventTypeSet.From(Definition.EventTypes);
    }

    /// <inheritdoc/>
    public Task Subscribe<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs = null,
        bool isReplayable = true,
        ObserverFilters? filters = null,
        bool reactivateRetired = true,
        bool automatic = false)
        where TObserverSubscriber : IObserverSubscriber
        => SubscribeWithGenerationDelivery<TObserverSubscriber>(type, eventTypes, siloAddress, EventGenerationDelivery.Compatibility, subscriberArgs, isReplayable, filters, reactivateRetired, automatic);

    /// <inheritdoc/>
    public Task SubscribeWithGenerationDelivery<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        EventGenerationDelivery generationDelivery,
        object? subscriberArgs = null,
        bool isReplayable = true,
        ObserverFilters? filters = null,
        bool reactivateRetired = true,
        bool automatic = false)
        where TObserverSubscriber : IObserverSubscriber =>
        SubscribeToEventTypes<TObserverSubscriber>(type, eventTypes, siloAddress, subscriberArgs, isReplayable, filters, reactivateRetired: reactivateRetired, automatic: automatic, generationDelivery: generationDelivery);

    /// <inheritdoc/>
    public async Task SubscribeToAllEvents<TObserverSubscriber>(
        ObserverType type,
        SiloAddress siloAddress,
        object? subscriberArgs = null,
        bool isReplayable = true,
        bool reactivateRetired = true)
        where TObserverSubscriber : IObserverSubscriber
    {
        ThrowIfSealed();
        SupersedeRecoveryAfterQuarantine();
        using var scope = logger.BeginObserverScope(_observerId, _observerKey);

        logger.Subscribing();
        logger.SubscribingToAllEvents();
        await using var admission = await AdmitRehearsalObserverStart();
        await EnsureObservedNamespaceExists();

        var storageWasReset = await ReloadObserverState();
        await _definitionReads.Read(observerDefinition.ReadStateAsync);
        await _failureReads.Read(failures.ReadStateAsync);
        if (!reactivateRetired && State.AlertDisposition == AlertDisposition.Retired) return;
        await ClaimDefinitionForKey(type);

        // The failures were re-read from storage; publish them so the gauges never keep counts from before the read.
        PublishFailedPartitionsGauge();
        await PositionAtForkPointWhenNew(storageWasReset);
        await ApplyPendingStartAtTail(storageWasReset);
        try
        {
            // The lifecycle is renewed for this subscription, so a failure from here on leaves the earlier one outdated.
            await BeginAlertLifecycle();
            if (!HoldsCursorAheadOfTail && !await LeaveEntryStrandedByFailedSetup())
            {
                await LeaveQuarantineForSubscription();
            }

            _subscriptionSetupFailed = true;
            await SetUpAllEventsSubscription<TObserverSubscriber>(type, siloAddress, subscriberArgs, isReplayable);
            await RecoverAfterSubscribing(leavesQuarantine: !HoldsCursorAheadOfTail);
            _subscriptionSetupFailed = await GetCurrentState() is CatchingUpInFlight;
        }
        catch
        {
            _subscriptionSetupFailed = true;
            throw;
        }
    }

    /// <inheritdoc/>
    public override IImmutableList<IState<ObserverState>> CreateStates() => new IState<ObserverState>[]
    {
        new Disconnected(),

        new Routing(
            _observerKey,
            observerDefinition,
            _eventSequence,
            storage,
            CurrentPartitionHoldsVersion,
            loggerFactory.CreateLogger<Routing>(),
            ScheduleOwnerlessReplayRepair)
        {
            ReplayStartOwnsHold = partition => HasQueuedPartitionReplayStart(partition) || HasUnconfirmedReplayStart(partition)
        },

        new Replay(
            _observerKey,
            observerDefinition,
            _jobsManager,
            storage,
            loggerFactory.CreateLogger<Replay>()),

        new QuarantinedObserver(
            _observerKey,
            loggerFactory.CreateLogger<QuarantinedObserver>()),

        new CatchingUpInFlight(
            _observerKey,
            observerDefinition,
            failures,
            _jobsManager,
            storage,
            loggerFactory.CreateLogger<CatchingUpInFlight>()),

        new Observing(
            _appendedEventsQueues,
            _observerKey.EventStore,
            _observerKey.Namespace,
            _observerKey.EventSequenceId,
            observerDefinition,
            _eventSequence,
            storage,
            loggerFactory.CreateLogger<Observing>())
    }.ToImmutableList();

    /// <inheritdoc/>
    public async Task Unsubscribe()
    {
        using (logger.BeginObserverScope(_observerId, _observerKey))
        {
            logger.Unsubscribed();
        }

        ReleaseOwedWake();
        await CancelWebhookProbe();
        SupersedeRecoveryAfterQuarantine();
        var wasHeldByClient = IsHeldByClient;
        _subscription = ObserverSubscription.Unsubscribed;

        // Pausing is not discarding: a reconnect can resume a job that already left these keys out.
        if (_catchUpSkipRound?.Skips.Values.Any(_ => _.HandedOut) != true) ClearCatchUpSkips();

        InvalidateLagGauge();
        ForgetDurableSubscription();
        ForgetSupersededRegistrations();
        await PauseJobs();
        await DisconnectAfterStateLeave();
        await PersistForgottenDurableSubscription();
        if (wasHeldByClient) await RecordSeenByClient(force: true);
    }

    /// <inheritdoc/>
    public async Task<bool> UnsubscribeIfInstallation(SubscriptionInstallationId expected)
    {
        if (!_subscription.IsSubscribed || _subscription.InstallationId != expected)
        {
            return false;
        }

        await Unsubscribe();
        return true;
    }

    /// <inheritdoc/>
    public async Task UnsubscribeIfMatchesClient(ConnectionId connectionId)
    {
        // Single-threaded grain — the check and the subscription change form an atomic action.
        // If a new client has already replaced the subscription, the old client's
        // disconnect cleanup must not tear down the new client's subscription.
        if (_subscription.IsSubscribed && _subscription.Targets.Count > 0)
        {
            var remaining = _subscription.Targets
                .Where(target => target.ConnectedClient!.ConnectionId != connectionId)
                .ToArray();
            if (remaining.Length == _subscription.Targets.Count)
            {
                LogClientDisconnected(connectionId, "not a current target, dropping any superseded registration");
                DropSupersededRegistration(connectionId);
                await PersistClientDeparture(connectionId);
                return;
            }

            if (remaining.Length > 0)
            {
                LogClientDisconnected(connectionId, "removing it from the fan-out targets");
                _subscription = _subscription with
                {
                    SiloAddress = remaining[0].SiloAddress,
                    Arguments = remaining[0].ConnectedClient,
                    Targets = remaining
                };
                await PersistClientDeparture(connectionId);
                return;
            }

            LogClientDisconnected(connectionId, "last target, promoting a superseded registration or unsubscribing");
            await PromoteSupersededRegistrationOrUnsubscribe();
            return;
        }

        if (_subscription.IsSubscribed &&
            _subscription.Arguments is ConnectedClient connectedClient &&
            connectedClient.ConnectionId != connectionId)
        {
            LogClientDisconnected(connectionId, "not the subscribed client, dropping any superseded registration");
            DropSupersededRegistration(connectionId);
            await PersistClientDeparture(connectionId);
            return;
        }

        if (_subscription.IsSubscribed && _subscription.Arguments is not ConnectedClient)
        {
            // Served by something that is not a connected client instance (a webhook, for example), so a connection
            // identifier says nothing about it. Only the registration that connection superseded can go.
            LogClientDisconnected(connectionId, "not served by a connected client, dropping any superseded registration");
            DropSupersededRegistration(connectionId);
            await PersistClientDeparture(connectionId);
            return;
        }

        if (!_subscription.IsSubscribed && OwesPromotion)
        {
            // Nobody holds the observer until the owed promotion runs, and unsubscribing would forget every standby. The
            // promotion unsubscribes the observer itself when no standby is left (#7151).
            LogClientDisconnected(connectionId, "a standby is about to take over, dropping any superseded registration");
            DropSupersededRegistration(connectionId);
            await PersistClientDeparture(connectionId);
            return;
        }

        LogClientDisconnected(connectionId, "unsubscribing");
        await Unsubscribe();
    }

    /// <inheritdoc/>
    public async Task ReceiveReminder(string reminderName, TickStatus status)
    {
        // What storage holds is unknown until the next activation reads it, so no reminder is released or acted on.
        if (_retirementClearingFailed) return;

        if (!HasReminderOwner())
        {
            await _alertMutationLock.WaitAsync();
            try
            {
                if (!_retirementClearingFailed && !HasReminderOwner())
                {
                    await UnregisterReminderNamed(reminderName);
                }
            }
            finally
            {
                _alertMutationLock.Release();
            }
            return;
        }

        if (reminderName == WebhookProbeReminderName)
        {
            await ReceiveWebhookProbeReminder();
            return;
        }
        if (reminderName == FailedPartitionWakeupReminderName)
        {
            await ReceiveFailedPartitionWakeup();
            return;
        }
        if (reminderName == AlertReminderName)
        {
            // The reminder is the heal path for a report lost with a previous activation, which a healthy-looking
            // activation cannot know about, so a tick always reports once.
            _alertReconciliationPending = true;
            await ReconcileAlertsIfNeeded();
            await ReleaseAlertReminderWhenSettled();
            return;
        }

        if (TryGetReactivationLifecycle(reminderName, out var retiredLifecycleId))
        {
            await ReceiveWebhookReactivationReminder(reminderName, retiredLifecycleId, status);
            return;
        }

        await ReceivePartitionRetryReminder(reminderName);
    }

    /// <summary>
    /// Gets a retry reminder name in a namespace disjoint from the alert reminder, regardless of the partition key.
    /// </summary>
    /// <param name="failureId">The failure episode to retry.</param>
    /// <returns>The bounded retry reminder name.</returns>
    internal static string PartitionReminderName(FailedPartitionId failureId) => $"cp:{failureId.Value:N}";

    /// <summary>
    /// Set subscription explicitly, without subscribing. This method is internal and visible to the test suite and only meant to be used with testing.
    /// </summary>
    /// <param name="subscription">Subscription to set.</param>
    internal void SetSubscription(ObserverSubscription subscription)
    {
        _subscription = subscription;
        ForgetPartitionProgress();
    }

    /// <summary>
    /// Gets whether a recovery owed after a quarantine ended has not yet settled, so the next clearance retries it.
    /// This is internal and visible to the test suite only.
    /// </summary>
    /// <returns>True if the recovery is still owed, false if not.</returns>
    internal bool OwesRecoveryAfterQuarantine() => _retryRecoveryAfterQuarantine;

    /// <summary>
    /// Records, in the observer's metrics, that the observer was quarantined.
    /// </summary>
    /// <remarks>
    /// Entering <see cref="QuarantinedObserver"/> on activation resumes a quarantine that was already counted when it
    /// began, so that entry is not counted again.
    /// </remarks>
    internal void RecordObserverQuarantined()
    {
        if (_resumingQuarantine)
        {
            _resumingQuarantine = false;
            return;
        }

        _metrics?.ObserverQuarantined();
    }

    /// <summary>
    /// Removes all reminders for currently failed partitions.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal async Task RemoveFailedPartitionReminders()
    {
        foreach (var partition in Failures.Partitions)
        {
            await RemoveReminder(partition);
        }
    }

    /// <summary>
    /// Stops all retry jobs for the current observer.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal async Task StopAllRetryFailedPartitionJobs()
    {
        var jobs = await _jobsManager.GetUnfinishedJobsOf<IRetryFailedPartition>();
        var stopTasks = jobs
            .Where(_ => _.Request is RetryFailedPartitionRequest request && request.ObserverKey == _observerKey)
            .Select(_ => _jobsManager.Stop(_.Id));
        await Task.WhenAll(stopTasks);
    }

    /// <summary>
    /// Resolves the state to enter on activation, retaining quarantine and keeping retired observers
    /// disconnected. Their replay metadata is retained for a fresh subscription, not a reason to start work.
    /// </summary>
    /// <returns>The type of the state to enter.</returns>
    protected override Type ResolveActivationState()
    {
        if (HoldsCursorAheadOfTail)
        {
            _resumingQuarantine = State.RunningState == ObserverRunningState.Quarantined;
            return typeof(QuarantinedObserver);
        }

        if (State.RunningState != ObserverRunningState.Quarantined)
        {
            return !_observerExists || IsRetired ? typeof(Disconnected) : base.ResolveActivationState();
        }

        _resumingQuarantine = true;
        return typeof(QuarantinedObserver);
    }

    /// <inheritdoc/>
    protected override async Task OnBeforeEnteringState(IState<ObserverState> state)
    {
        // Choreography clears its leaving flag after OnAfterLeavingState returns, not inside that hook.
        CompleteStateLeave();
        if (state is Replay) ForgetPartitionProgress();
        ResetRecoveryFlagsForEntering(state);
        _isQuarantined = state is QuarantinedObserver;
        if (state is BaseObserverState { RunningState: not ObserverRunningState.Active }) InvalidateLagGauge();
        await _alertMutationLock.WaitAsync();
        try
        {
            if (state is BaseObserverState observerState)
            {
                TrackQuarantineAlertFor(observerState);
                State = State with { RunningState = observerState.RunningState };
                RecordCursorQuarantineReason();
                ApplyRunningState(observerState.RunningState);
            }
        }
        finally
        {
            _alertMutationLock.Release();
        }

        _replayStartInFlight = state is Replay;
        BeginTransitionHook();
    }

    /// <inheritdoc/>
    protected override async Task OnAfterEnteringState(IState<ObserverState> state)
    {
        _stateTransitionInProgress = false;
        _replayStartInFlight = false;
        KeepWhatWasRecordedDuringTransitionHook();
        PublishRunningStateGauge();
        await RecoverSubscriptionAfterLeaving();
        if (state is States.Replay { StartRefusal: { } refusal })
        {
            // Nothing drives this replay forward, so it settles no owed recovery; routing decides that afresh.
            await SettleRefusedReplayStart(refusal);
            return;
        }

        if (state is QuarantinedObserver) await ReconcileWebhookProbe();
        if (state is Observing) await DrainCatchUpPartitionReplays();
        if (SettlesOwedRecovery(state))
        {
            // Settled: the observer is driven forward again, or routing legitimately disconnected an empty
            // explicitly-typed subscription. The initial Disconnected entry still owes its recovery.
            _retryRecoveryAfterQuarantine = false;
            _owedRecoveryAttempts = 0;
            if (state is Observing observing) observing.HasEntered = true;
            return;
        }

        if (state is Disconnected && _recoverSubscriptionAfterQuarantine)
        {
            _recoverSubscriptionAfterQuarantine = false;
            if (_subscription.IsSubscribed)
            {
                await RecoverAfterQuarantine();
            }
        }
    }

    static bool IsNamedByRetryReminder(FailedPartition partition, string reminderName) =>
        PartitionReminderName(partition.Id) == reminderName || partition.Partition.ToString() == reminderName;

    static void ThrowIfPinsMultipleGenerations(IEnumerable<EventType> eventTypes)
    {
        var duplicate = eventTypes.GroupBy(_ => _.Id).FirstOrDefault(_ => _.Select(type => type.Generation).Distinct().Count() > 1);
        if (duplicate is not null)
        {
            throw new ObserverPinsMultipleGenerationsOfEventType(duplicate.Key);
        }
    }

    static bool FiltersAreEqual(ObserverFilters? left, ObserverFilters? right)
    {
        if (left is null || right is null)
        {
            return ReferenceEquals(left, right);
        }

        // ObserverFilters is a record, but its Tags collection makes the generated equality a
        // reference comparison - two identical registrations from different client instances
        // would never be considered equal. Compare structurally instead.
        return left.Tags.ToHashSet().SetEquals(right.Tags) &&
               Equals(left.EventSourceType, right.EventSourceType) &&
               Equals(left.EventStreamType, right.EventStreamType);
    }

    bool SettlesOwedRecovery(IState<ObserverState> state) =>
        state is Observing or States.Replay || IsEmptySubscriptionDisconnect(state);

    bool IsEmptySubscriptionDisconnect(IState<ObserverState> state) =>
        state is Disconnected &&
        !_recoverSubscriptionAfterQuarantine &&
        _subscription.IsSubscribed &&
        _subscription.EventTypes.Count == 0 &&
        !State.SubscribesToAllEvents;

    void ActivationCheckpoint(string completedStep, CancellationToken cancellationToken)
    {
        _activationStep = completedStep;
        cancellationToken.ThrowIfCancellationRequested();
    }

    async Task Deactivate(DeactivationReason reason, CancellationToken cancellationToken)
    {
        try
        {
            WithdrawLagGauge();
            if (_removed || !HasWritableSnapshot)
            {
                await base.OnDeactivateAsync(reason, cancellationToken);
                return;
            }

            using (logger.BeginObserverScope(_observerId, _observerKey))
            {
                logger.Deactivating(reason.ReasonCode, reason.Description);
            }

            await DrainWebhookProbe();
            await FlushDebouncedProgressState();
            if (!HasWritableSnapshot)
            {
                await base.OnDeactivateAsync(reason, cancellationToken);
                return;
            }

            // An observer released as idle is disconnected already and has nothing left to write, the same as at shutdown.
            // One released as dormant keeps its subscription - the record in its state and the entry in the queue - so an event wakes it.
            // If the queue cannot keep it (an event reached its lane since the release was asked for), it leaves the ordinary way.
            var releasedAsDormant = reason.ReasonCode != DeactivationReasonCode.ShuttingDown && IsReleasedAsDormant;
            var keepsSubscription = releasedAsDormant && await KeepQueueEntryForDormantRelease();
            if (releasedAsDormant && !keepsSubscription)
            {
                // The queue could not keep the entry (it was collected, is draining, holds none or has events in a lane), but
                // nothing the observer owns is lost: its stored state is still running with the record of its subscription, and
                // the routing table and its cursor are what wake it. Disconnecting it here would persist a loss that nothing
                // repairs for an observer no client serves, so it leaves the queue and the stored state stays as it is.
                logger.DormantReleaseWasNotKept();
                if (await GetCurrentState() is Observing observing)
                {
                    await observing.LeaveQueue();
                }

                await base.OnDeactivateAsync(reason, cancellationToken);
            }
            else if (reason.ReasonCode != DeactivationReasonCode.ShuttingDown && !IsReleasedAsIdle && !keepsSubscription)
            {
                // An observer that still owes itself to a standby keeps the record that names it for the next activation.
                if (!OwesPromotion || _subscription.IsSubscribed)
                {
                    ForgetDurableSubscription();
                }

                await TransitionTo<Disconnected>();
                await PersistForgottenDurableSubscription();
                await base.OnDeactivateAsync(reason, cancellationToken);
            }
        }
        finally
        {
            UnregisterFromSupervisor();
            ReleaseGauge();
            Dispose();
        }
    }

    bool CannotWriteState() => _disposed || _stateWritingSuspended || !HasWritableSnapshot || !KeyOwnsDefinition;

    void ResetRecoveryFlagsForEntering(IState<ObserverState> state)
    {
        // Any transition supersedes a recovery scheduled for when a requested leave enters Disconnected. Entering
        // Disconnected is how that leave completes, so only that keeps it.
        if (state is not Disconnected)
        {
            _recoverSubscriptionAfterQuarantine = false;
        }

        // A recovery owed after quarantine stays retryable until it settles. Entering a transient state does not
        // settle it: the transition carrying it onward is dropped if persisting that entry fails. A new quarantine
        // supersedes it, since clearing that one owes a recovery of its own.
        if (state is QuarantinedObserver)
        {
            _retryRecoveryAfterQuarantine = false;
            _owedRecoveryAttempts = 0;
        }

        if (state is States.Replay)
        {
            _lastQueueRejoin = null;
        }
    }

    void TrackQuarantineAlertFor(BaseObserverState observerState)
    {
        var wasQuarantined = State.RunningState == ObserverRunningState.Quarantined;
        var isQuarantined = observerState.RunningState == ObserverRunningState.Quarantined;
        if (isQuarantined && !wasQuarantined)
        {
            _quarantineEpisodeId = Guid.NewGuid();
            ChangeAlertState();
        }
        else if (!isQuarantined && wasQuarantined)
        {
            if (_quarantineEpisodeId is { } episode && !_alertEndings.ContainsKey(new(episode)))
            {
                RememberQuarantineEnding(Concepts.Alerts.AlertClearedReason.Cleared);
            }

            _quarantineEpisodeId = null;
            ChangeAlertState();
        }
    }

    /// <summary>
    /// Reloads stored progress without replacing this activation's identity or quarantine.
    /// </summary>
    /// <returns>True if storage no longer has a record for this observer, false if it does.</returns>
    async Task<bool> ReloadObserverState()
    {
        await _stateReads.Read(ReadStateAsync);
        var storageWasReset = State.Identifier == ObserverId.Unspecified;
        if (storageWasReset) _pendingFirstPosition = null;
        State = State with { Identifier = _observerId };
        if (IsQuarantined)
        {
            State = State with { RunningState = ObserverRunningState.Quarantined };
        }

        await ReloadRunningStateHistory(storageWasReset);

        // A reload during a transition hook is newer than the snapshot the hook was handed; keep it from being reverted.
        RecordedHandlingState();
        return storageWasReset;
    }

    async Task SubscribeToEventTypes<TObserverSubscriber>(
        ObserverType type,
        IEnumerable<EventType> eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs,
        bool isReplayable,
        ObserverFilters? filters,
        bool additive = false,
        bool recovering = false,
        bool reactivateRetired = true,
        bool automatic = false,
        EventGenerationDelivery generationDelivery = EventGenerationDelivery.Compatibility)
        where TObserverSubscriber : IObserverSubscriber
    {
        await using var admission = await AdmitRehearsalObserverStart();
        eventTypes = eventTypes.ToArray();
        await ValidateGenerationDelivery(eventTypes, generationDelivery);

        if (!automatic)
        {
            _recoverSubscriptionAfterQuarantine = false;
            if (!recovering)
            {
                await EnsureObservedNamespaceExists();
            }
        }

        // Automatic kernel subscription cannot revive a retired observer or a sealed activation.
        // Ordinary Subscribe keeps its explicit-registration semantics, including throwing when sealed.
        if (IsAdditiveSubscriptionBlocked(additive)) return;
        ThrowIfSealed();
        if (_retirementClearingFailed) throw new ObserverActivationSealed(_observerKey);
        await ThrowIfServedByAnotherTransport(typeof(TObserverSubscriber), subscriberArgs);
        if (recovering && !await NeedsSubscriptionRecovery(EventTypeSet.From(eventTypes))) return;

        // Only a subscription that may end quarantine supersedes recovery owed by an earlier clearance.
        var leavesQuarantine = !automatic && !recovering && !HoldsCursorAheadOfTail;
        if (leavesQuarantine)
        {
            await CancelWebhookProbe();
            SupersedeRecoveryAfterQuarantine();
        }

        if (additive)
        {
            // Merge inside the serialized observer turn, retaining newer concurrent registrations.
            eventTypes = MergeSubscribedEventTypes(eventTypes);
        }

        try
        {
            var eventTypeSchemas = await storage.GetEventStore(_observerKey.EventStore).EventTypes.GetFor(eventTypes);
            _eventTypeSchemas = eventTypeSchemas.ToDictionary(s => s.Type);

            // Another instance of a client already being observed for needs only to be added as a fan-out target.
            if (!additive && !recovering && !automatic && subscriberArgs is ConnectedClient connectedClient &&
                await TryHandOverToAnotherClientInstance<TObserverSubscriber>(type, eventTypes, siloAddress, connectedClient, isReplayable, filters, generationDelivery))
            {
                return;
            }

            using var scope = logger.BeginObserverScope(_observerId, _observerKey);

            // Ordinary subscription and automatic reconciliation re-read storage, including after a shared
            // test silo's database reset, but must not let a stale snapshot overwrite an interleaved quarantine.
            // Recovery retains live progress rather than reloading a stale persisted position.
            var storageWasReset = false;
            if (!recovering)
            {
                var wasQuarantined = IsQuarantined;
                storageWasReset = await ReloadObserverState();

                await _definitionReads.Read(observerDefinition.ReadStateAsync);
                await _failureReads.Read(failures.ReadStateAsync);
                if (storageWasReset && wasQuarantined && IsQuarantined)
                {
                    // The quarantine belonged to a wiped world. Discard it only after all state has been reloaded,
                    // so routing cannot act on stale definitions or failures from that world.
                    DiscardQuarantineFromWipedWorld();
                    await LeaveQuarantineToRouting();
                }
            }

            if (IsRetiredAndNotReactivating(reactivateRetired)) return;
            if (State.WebhookRetirement is not null && (automatic || recovering || !typeof(IWebhookObserverSubscriber).IsAssignableFrom(typeof(TObserverSubscriber)))) return;

            // Only an accepted subscription may move the definition; persist ownership before any cleanup writes.
            await ClaimDefinitionForKey(type);

            // The failures may have been re-read from storage; publish them so the gauges never keep counts from before.
            PublishFailedPartitionsGauge();
            await PositionAtForkPointWhenNew(storageWasReset);
            await ApplyPendingStartAtTail(storageWasReset);
            await CaptureInitialPosition<TObserverSubscriber>(storageWasReset, type);
            var clearingWebhookRetirement = State.WebhookRetirement is not null;
            if (!clearingWebhookRetirement) await BeginAlertLifecycle();
            var webhookSubscription = typeof(IWebhookObserverSubscriber).IsAssignableFrom(typeof(TObserverSubscriber));
            if (webhookSubscription)
            {
                await SetUpSubscription<TObserverSubscriber>(type, eventTypes, siloAddress, subscriberArgs, isReplayable, filters, generationDelivery);

                // Automatic and recovering calls have returned above, so only an explicit registration, or the manager's
                // retry of one, gets here.
                Guid? reactivation = clearingWebhookRetirement ? State.AlertLifecycleId : null;
                if (!await ValidateStoredWebhookTarget(reactivation)) return;
                if (clearingWebhookRetirement) await ClearWebhookRetirement();
            }

            if (recovering)
            {
                // A failed entry write can strand the machine in CatchingUpInFlight, which cannot enter
                // itself. Leave it without resetting progress or granting authority to release quarantine.
                _subscriptionSetupFailed = true;
                await TransitionTo<Disconnected>();
            }
            else if (!await LeaveEntryStrandedByFailedSetup() && !automatic && !HoldsCursorAheadOfTail)
            {
                await LeaveQuarantineForSubscription();
            }

            _subscriptionSetupFailed = true;
            if (!webhookSubscription)
            {
                await SetUpSubscription<TObserverSubscriber>(type, eventTypes, siloAddress, subscriberArgs, isReplayable, filters, generationDelivery);
            }
            await RecoverAfterSubscribing(leavesQuarantine);

            // CatchingUpInFlight always schedules an onward transition on entry. Remaining there after
            // recovery returns means a failed entry write stranded it, and an ordinary retry could not re-enter.
            // Healthy asynchronous catch-up and deferred routing are separate from that setup failure.
            _subscriptionSetupFailed = await GetCurrentState() is CatchingUpInFlight;
        }
        catch
        {
            _subscriptionSetupFailed = true;
            throw;
        }
    }

    bool IsRetiredAndNotReactivating(bool reactivateRetired) => !reactivateRetired && State.AlertDisposition == AlertDisposition.Retired;

    bool IsAdditiveSubscriptionBlocked(bool additive) => additive && (_removed || IsRetired);

    void DiscardQuarantineFromWipedWorld()
    {
        // The entry time belongs to the discarded episode, not to a future quarantine.
        _quarantineRunningStateChangedAt = null;
        _webhookProbe = null;
        _armWebhookProbe = false;
        _recoverSubscriptionAfterQuarantine = false;
        ReleaseOwedWake();
        _isPreparingCatchup = false;
        NotePreparationEnded();
        ClearCatchUpSkips();
        _catchupRecoveryAttempts = 0;
        _subscription = ObserverSubscription.Unsubscribed;
        InvalidateLagGauge();
        ForgetDurableSubscription();
        AbandonStaleRecord();
        ForgetSupersededRegistrations();
    }

    async Task SetUpSubscription<TObserverSubscriber>(
        ObserverType type,
        IEnumerable<EventType> eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs,
        bool isReplayable,
        ObserverFilters? filters,
        EventGenerationDelivery generationDelivery,
        Func<bool>? cannotReconcile = null)
        where TObserverSubscriber : IObserverSubscriber
    {
        if (cannotReconcile?.Invoke() is true) return;
        var owner = GetOwner<TObserverSubscriber>();
        logger.Subscribing();
        var eventTypeIds = eventTypes.Select(et => et.Id).ToArray();
        logger.SubscribingWithEventTypes(eventTypeIds.Length, string.Join(", ", eventTypeIds));

        observerDefinition.State = observerDefinition.State with
        {
            EventSequenceId = _observerKey.EventSequenceId,
            Type = type,
            Owner = owner,
            EventTypes = eventTypes,
            IsReplayable = isReplayable,
            GenerationDelivery = generationDelivery
        };
        await observerDefinition.WriteStateAsync();

        if (cannotReconcile?.Invoke() is true) return;
        ApplySubscription<TObserverSubscriber>(eventTypes, siloAddress, subscriberArgs, isReplayable, filters, generationDelivery);
        RecordDurableSubscription();

        State = State with { SubscribesToAllEvents = false };
        await WriteStateAsync();
        if (subscriberArgs is ConnectedClient) await RecordSeenByClient(force: true);
    }

    async Task SetUpAllEventsSubscription<TObserverSubscriber>(
        ObserverType type,
        SiloAddress siloAddress,
        object? subscriberArgs,
        bool isReplayable,
        Func<bool>? cannotReconcile = null)
        where TObserverSubscriber : IObserverSubscriber
    {
        if (cannotReconcile?.Invoke() is true) return;
        observerDefinition.State = observerDefinition.State with
        {
            EventSequenceId = _observerKey.EventSequenceId,
            Type = type,
            Owner = GetOwner<TObserverSubscriber>(),
            EventTypes = [],
            IsReplayable = isReplayable
        };
        await observerDefinition.WriteStateAsync();

        if (cannotReconcile?.Invoke() is true) return;
        ForgetPartitionProgress();
        _subscription = new(
            _observerId,
            _observerKey,
            [],
            typeof(TObserverSubscriber),
            GetSubscriptionAddress<TObserverSubscriber>(siloAddress),
            subscriberArgs,
            isReplayable)
        {
            InstallationId = SubscriptionInstallationId.New()
        };
        ForgetSupersededRegistrations();
        RecordDurableSubscription();

        State = State with { SubscribesToAllEvents = true };
        await WriteStateAsync();
        if (subscriberArgs is ConnectedClient) await RecordSeenByClient(force: true);
    }

    async Task ValidateGenerationDelivery(IEnumerable<EventType> eventTypes, EventGenerationDelivery generationDelivery)
    {
        if (generationDelivery != EventGenerationDelivery.Pinned) return;
        ThrowIfPinsMultipleGenerations(eventTypes);
        var eventTypesStorage = storage.GetEventStore(_observerKey.EventStore).EventTypes;
        foreach (var eventType in eventTypes)
        {
            if (!await eventTypesStorage.HasFor(eventType.Id, eventType.Generation))
            {
                throw new EventTypeGenerationNotRegisteredForObserver(eventType);
            }
        }
    }

    void ApplySubscription<TObserverSubscriber>(
        IEnumerable<EventType> eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs,
        bool isReplayable,
        ObserverFilters? filters,
        EventGenerationDelivery generationDelivery)
        where TObserverSubscriber : IObserverSubscriber
    {
        ForgetPartitionProgress();
        if (subscriberArgs is not ConnectedClient connectedClient)
        {
            ForgetSupersededRegistrations();
            _subscription = new(
                _observerId,
                _observerKey,
                EventTypeSet.From(eventTypes),
                typeof(TObserverSubscriber),
                GetSubscriptionAddress<TObserverSubscriber>(siloAddress),
                subscriberArgs,
                isReplayable,
                filters)
            {
                GenerationDelivery = generationDelivery,
                InstallationId = SubscriptionInstallationId.New()
            };
            return;
        }

        var target = new ObserverSubscriberTarget(siloAddress, connectedClient);
        if (CanFanOutInto<TObserverSubscriber>(eventTypes, filters, generationDelivery))
        {
            DropSupersededRegistration(connectedClient.ConnectionId);

            // Another instance of the same client is already subscribed with an identical
            // definition - add this instance as a fan-out target instead of replacing the
            // subscription. The stable ordering keeps partition selection deterministic.
            var targets = _subscription.Targets
                .Where(existing => existing.ConnectedClient!.ConnectionId != connectedClient.ConnectionId)
                .Append(target)
                .OrderBy(existing => existing.ConnectedClient!.ConnectionId.Value)
                .ToArray();
            _subscription = _subscription with
            {
                SiloAddress = targets[0].SiloAddress,
                Arguments = targets[0].ConnectedClient,
                Targets = targets,
                InstallationId = SubscriptionInstallationId.New()
            };
            return;
        }

        // The registrations whose targets this replaces are kept, so the observer can hand over to one of them
        // when the client that now owns the subscription leaves.
        SupersedeTargetsOtherThan(connectedClient.ConnectionId);
        var observerType = observerDefinition.State.Type;
        _resubscribe = CreateResubscribeDefinition<TObserverSubscriber>(observerType, eventTypes, isReplayable, filters, generationDelivery);

        _subscription = new(
            _observerId,
            _observerKey,
            EventTypeSet.From(eventTypes),
            typeof(TObserverSubscriber),
            siloAddress,
            subscriberArgs,
            isReplayable,
            filters)
        {
            Targets = [target],
            GenerationDelivery = generationDelivery,
            InstallationId = SubscriptionInstallationId.New()
        };
    }

    bool CanFanOutInto<TObserverSubscriber>(IEnumerable<EventType> eventTypes, ObserverFilters? filters, EventGenerationDelivery generationDelivery)
        where TObserverSubscriber : IObserverSubscriber =>
        _subscription.IsSubscribed &&
        _subscription.Targets.Count > 0 &&
        _subscription.SubscriberType == typeof(TObserverSubscriber) &&
        _subscription.GenerationDelivery == generationDelivery &&
        _subscription.EventTypes.ToHashSet().SetEquals(eventTypes) &&
        FiltersAreEqual(_subscription.Filters, filters);

    void RemoveSubscriberTarget(ObserverSubscriberTarget target)
    {
        var remaining = _subscription.Targets
            .Where(existing => existing.ConnectedClient?.ConnectionId != target.ConnectedClient?.ConnectionId)
            .ToArray();
        _subscription = remaining.Length > 0
            ? _subscription with
            {
                SiloAddress = remaining[0].SiloAddress,
                Arguments = remaining[0].ConnectedClient,
                Targets = remaining
            }
            : _subscription with { Targets = [] };
    }

    ObserverOwner GetOwner<TObserverSubscriber>()
        where TObserverSubscriber : IObserverSubscriber => typeof(TObserverSubscriber) switch
        {
            Type t when t.IsAssignableTo(typeof(IAmOwnedByClient)) => ObserverOwner.Client,
            Type t when t.IsAssignableTo(typeof(IAmOwnedByKernel)) => ObserverOwner.Kernel,
            _ => ObserverOwner.None
        };

    /// <summary>
    /// Stops all non-replay observer jobs that are currently preparing or running so they can be resumed when the observer reconnects.
    /// Replay jobs are excluded because they are managed independently of the observer's subscription lifecycle.
    /// </summary>
    async Task PauseJobs()
    {
        var allJobs = await _jobsManager.GetUnfinishedJobs();

        // Explicitly do not pause replay jobs.
        var pauseTasks = allJobs
            .Where(job => job is { Request: IObserverJobRequest observerJobRequest } &&
                          observerJobRequest is not ReplayObserverRequest &&
                          ShouldPauseJob(job.Status) &&
                          observerJobRequest.ObserverKey == _observerKey)
            .Select(job => _jobsManager.Stop(job.Id));
        await Task.WhenAll(pauseTasks);
        return;

        static bool ShouldPauseJob(JobStatus status) => status is JobStatus.Running or JobStatus.PreparingJob or JobStatus.PreparingSteps or JobStatus.StartingSteps;
    }

    async Task RecoverAfterSubscribing(bool leavesQuarantine)
    {
        if (leavesQuarantine && IsQuarantined)
        {
            // The leave was only scheduled because quarantine entry is still stopping its retry work. The new
            // subscription is in place, so recover once the leave has actually entered Disconnected.
            _recoverSubscriptionAfterQuarantine = true;
            _retryRecoveryAfterQuarantine = true;
            return;
        }

        if (IsQuarantined)
        {
            await ReconcileWebhookProbe();
            return;
        }

        // A subscription can finish while the preceding transition is still unsubscribing its queue.
        // Choreography only admits nested transitions during entry, so recover after the leave completes.
        if (_leavingState)
        {
            _recoverSubscriptionAfterLeaving = true;
            return;
        }

        _recoverSubscriptionAfterLeaving = false;
        await RecoverSubscribedObserver();
    }

    Task RecoverAfterQuarantine()
    {
        // Recovery only schedules the transition out of Disconnected when called from its entry hook. That transition
        // runs after Disconnected is persisted, and is dropped if the write fails, after this method has returned.
        // Keep the recovery owed until a settled state is entered, so the operator's next clearance retries it.
        _retryRecoveryAfterQuarantine = true;
        return RecoverSubscribedObserver();
    }

    /// <summary>
    /// Cancels any recovery owed after a quarantine ended, including one that is running right now.
    /// </summary>
    /// <remarks>
    /// Unsubscribing, a subscription that may end quarantine, and wiping the world quarantine belonged to all replace
    /// the subscription that recovery was for. A recovery entered from the <see cref="Disconnected"/> entry hook can
    /// be running in an interleaved call while one of them happens, so moving the generation on is what stops it from
    /// resuming jobs, retrying partitions or starting catch-up for a subscription that is no longer there.
    /// </remarks>
    void SupersedeRecoveryAfterQuarantine()
    {
        _recoverSubscriptionAfterQuarantine = false;
        _retryRecoveryAfterQuarantine = false;
        _owedRecoveryAttempts = 0;
        _recoveryGeneration++;
    }

    /// <summary>
    /// Retries a recovery owed after a quarantine ended that never reached a settled state.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task RetryRecoveryAfterQuarantine()
    {
        switch (await GetCurrentState())
        {
            case Disconnected:
                await RecoverAfterQuarantine();
                break;

            case Routing or CatchingUpInFlight:
                // Stranded in a transient state whose onward transition was dropped. Disconnected owns recovery.
                _recoverSubscriptionAfterQuarantine = true;
                await TransitionTo<Disconnected>();
                break;
        }
    }

    /// <summary>
    /// Gets whether a recovery has been overtaken since it started, so it must not act any further.
    /// </summary>
    /// <param name="recovery">The generation the recovery captured when it started.</param>
    /// <returns>True if the recovery must stop, false if it may carry on.</returns>
    bool IsRecoverySuperseded(int recovery) =>
        IsQuarantined || !_subscription.IsSubscribed || recovery != _recoveryGeneration;

    async Task RecoverSubscribedObserver()
    {
        // A newer recovery, an unsubscription or a new subscription supersedes this one. Every await below can let
        // one of those run in between, so the recovery rechecks before each step and before its onward transition.
        var recovery = ++_recoveryGeneration;
        _recoveriesInProgress++;
        try
        {
            if (await TransitionToReplayIfNeeded(recovery))
            {
                return;
            }

            await ResumeJobs(recovery);
            if (IsRecoverySuperseded(recovery))
            {
                return;
            }

            // Recovering failed partitions starts one job per partition through the jobs manager. An observer
            // that has accumulated hundreds of them - a reactor whose handler was broken for a week - spends
            // longer than the caller's 30 second grain-call budget in that loop, so the Subscribe never
            // returned: the client timed out, retried, and the observer was recorded as never subscribed.
            // Subscribing is about wiring the subscriber up; recovery is work the observer owes afterwards, in
            // bounded turns of its own that repeated subscribes do not multiply - see Observer.PartitionRecovery.cs.
            // Clearing quarantine on a subscribed observer owes the same recovery.
            await TryRecoverAllFailedPartitions();
            SeedSuspectedSkipOwnership();
            await TransitionTo<CatchingUpInFlight>();
        }
        finally
        {
            _recoveriesInProgress--;
        }
    }

    async Task ResumeJobs(int recovery)
    {
        if (IsRecoverySuperseded(recovery))
        {
            return;
        }

        var unfilteredJobs = await _jobsManager.GetUnfinishedJobs();
        if (IsRecoverySuperseded(recovery))
        {
            return;
        }

        // Explicitly do not resume replay jobs.
        var resumeTasks = unfilteredJobs
            .Where(job => job is { Request: IObserverJobRequest observerJobRequest } &&
                          observerJobRequest is not ReplayObserverRequest &&
                          ShouldResumeJob(job.Status) &&
                          observerJobRequest.ObserverKey == _subscription.ObserverKey)
            .Select(job => IsRecoverySuperseded(recovery)
                ? Task.CompletedTask
                : _jobsManager.Resume(job.Id));
        await Task.WhenAll(resumeTasks);
        return;

        static bool ShouldResumeJob(JobStatus status) => status is not JobStatus.Failed and not JobStatus.CompletedSuccessfully
            and not JobStatus.CompletedWithFailures and not JobStatus.Removing;
    }

    async Task RemoveReminder(FailedPartition partition)
    {
        await UnregisterReminderNamed(PartitionReminderName(partition.Id));
        var partitionName = partition.Partition.ToString();
        if (partitionName != AlertReminderName && partitionName != FailedPartitionWakeupReminderName && !TryGetReactivationLifecycle(partitionName, out _))
        {
            await UnregisterReminderNamed(partitionName);
        }
    }

    async Task UnregisterReminderNamed(string reminderName)
    {
        if (reminderName == FailedPartitionWakeupReminderName) _failedPartitionWakeup = null;
        var reminder = await this.GetReminder(reminderName);
        if (reminder is not null)
        {
            await this.UnregisterReminder(reminder);
        }
    }

    class WriteSuspension : IDisposable
    {
        readonly Observer _observer;

        public WriteSuspension(Observer observer)
        {
            _observer = observer;
            _observer._stateWritingSuspended = true;
        }

        public void Dispose() => _observer._stateWritingSuspended = false;
    }
}
