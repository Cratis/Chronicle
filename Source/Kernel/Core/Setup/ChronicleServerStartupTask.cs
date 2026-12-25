// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Patching;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Generations.Admission;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.Reactors.Kernel;
using Cratis.Chronicle.Occurrences;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Kernel;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Setup.Authentication;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Orleans.Hosting;

/// <summary>
/// Represents a startup task for Chronicle.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for storing data.</param>
/// <param name="eventTypes"><see cref="IEventTypes"/> for managing kernel event types.</param>
/// <param name="reactors"><see cref="IReactors"/> for managing kernel reactors.</param>
/// <param name="patternCapture"><see cref="IPatternCapture"/> for observing events for behavior pattern mining.</param>
/// <param name="projectionsServiceClient"><see cref="IProjectionsServiceClient"/> for registering projections with local silos.</param>
/// <param name="kernelProjections"><see cref="IKernelProjections"/> for registering the projections the kernel declares for itself.</param>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="authenticationService"><see cref="IAuthenticationService"/> for managing authentication.</param>
/// <param name="storageErrorClassifier"><see cref="IStorageErrorClassifier"/> for recognizing the active storage provider's own transient failures.</param>
/// <param name="patchRunner">The <see cref="IPatchRunner"/> that applies pending patches.</param>
/// <param name="clusterReleases">The published releases for startup diagnostics.</param>
/// <param name="kernelProjectionRetries">The background retries for deferred kernel projection registrations.</param>
/// <param name="busySilos"><see cref="IBusySilos"/> for telling a busy silo apart from one that cannot be reached.</param>
/// <param name="options">The <see cref="Cratis.Chronicle.Configuration.ChronicleOptions"/>, for how long a busy silo is waited for.</param>
/// <param name="logger">The logger.</param>
/// <param name="timeProvider">Optional <see cref="TimeProvider"/> the retry backoff waits on; defaults to <see cref="TimeProvider.System"/>.</param>
/// <param name="generationFloorAdmission">Optional read-only generation admission; defaults to the real storage-backed admission.</param>
/// <param name="storeEntitlementsCache">The local silo's entitlement snapshot cache.</param>
/// <param name="federationRegistry">Optional federation registry whose configured bindings and grants are bootstrapped at startup.</param>
/// <param name="applicationLifetime">Optional host lifetime whose stopping signal also stops the deferred background work.</param>
/// <param name="jobRecoveryBudget">Optional budget for resuming persisted jobs before the node reports ready; defaults to 30 seconds.</param>
/// <param name="startupMetrics">Optional observable startup metrics for this silo.</param>
/// <remarks>
/// Every step in <see cref="Execute"/> is a grain call that can land on a sibling silo, and every
/// silo runs this task as it starts. A sibling that has not stabilized yet answers none of them, and
/// an unhandled timeout here terminates the whole host - which is how one slow silo took both
/// replicas into a reinforcing crash loop: each restart took a new address the other silo then could
/// not reach either, while consuming applications saw nothing but timeouts. Retrying membership
/// instability as a class is what breaks that loop, and is why this does not special-case whichever
/// call site was unlucky enough to be the one that raced. See <see cref="SiblingSiloInstability"/>
/// for what counts as instability and what is still allowed to fail on the first attempt.
/// <para>
/// Several steps also provision SQL Server/PostgreSQL databases and schemas the first time a store
/// or namespace is touched, and several kernels can race that provisioning exactly as they can race
/// a sibling silo. A command timeout or connection failure from that contention is the storage
/// provider's own transient failure, not cluster instability, so it is recognized through the
/// registered <see cref="IStorageErrorClassifier"/> instead of being folded into
/// <see cref="SiblingSiloInstability"/>, which stays provider-agnostic.
/// </para>
/// </remarks>
internal sealed partial class ChronicleServerStartupTask(
    IStorage storage,
    IEventTypes eventTypes,
    IReactors reactors,
    IPatternCapture patternCapture,
    IProjectionsServiceClient projectionsServiceClient,
    IKernelProjections kernelProjections,
    IGrainFactory grainFactory,
    IAuthenticationService authenticationService,
    IStorageErrorClassifier storageErrorClassifier,
    IPatchRunner patchRunner,
    IClusterReleases clusterReleases,
    IKernelProjectionRegistrationRetries kernelProjectionRetries,
    IBusySilos busySilos,
    IOptions<Cratis.Chronicle.Configuration.ChronicleOptions> options,
    ILogger<ChronicleServerStartupTask> logger,
    TimeProvider? timeProvider = null,
    IGenerationFloorAdmission? generationFloorAdmission = null,
    Cratis.Chronicle.Security.IStoreEntitlementsCache? storeEntitlementsCache = null,
    Cratis.Chronicle.Federation.IFederationRegistry? federationRegistry = null,
    IHostApplicationLifetime? applicationLifetime = null,
    TimeSpan? jobRecoveryBudget = null,
    StartupMetrics? startupMetrics = null) : ILifecycleParticipant<ISiloLifecycle>
{
    /// <summary>
    /// How many times a step is attempted before its failure is believed.
    /// </summary>
    /// <remarks>
    /// Each attempt already absorbs Orleans' own 30 second response timeout, and the backoff adds
    /// half a minute on top, so the budget spans several minutes of cluster formation - longer than
    /// membership normally takes to settle. A step still failing after that is not waiting on a
    /// sibling silo. Required steps fail the host; optional pattern capture is logged and reconciled later.
    /// </remarks>
    const int MaxAttempts = 5;

    /// <summary>
    /// How many rounds of <see cref="MaxAttempts"/> a required step is tried before the host is failed.
    /// </summary>
    /// <remarks>
    /// A sibling that is gone, a cluster that has not formed, or storage that does not answer can take a while to
    /// recover, so a required step tries for a long while, unready, before it is believed to be broken (#5676, #4068).
    /// A timeout against a silo that is up - this one, or a sibling the cluster reports as active - is not counted at
    /// all: that silo is busy catching up, and stopping the process then only restarts the same backlog. That wait has its
    /// own, much longer limit instead (<see cref="Cratis.Chronicle.Configuration.Startup.BusySiloWaitLimit"/>).
    /// </remarks>
    const int MaxRounds = 10;

    /// <summary>
    /// How many observers are activated at once while startup rehydrates them.
    /// </summary>
    const int MaxConcurrentObserverActivations = 32;

    /// <summary>
    /// How many hours a recommendation is protected while its subject registers.
    /// </summary>
    const int OrphanGracePeriodHours = 1;

    /// <summary>
    /// How many times a required step waits for a busy silo before the wait is reported as an error rather than a warning.
    /// </summary>
    /// <remarks>
    /// Each wait already includes Orleans' 30 second response timeout, so this is several minutes of waiting. The silo
    /// keeps waiting after that - restarting it only restarts the backlog - but an operator should see it, until
    /// <see cref="Cratis.Chronicle.Configuration.Startup.BusySiloWaitLimit"/> is spent.
    /// </remarks>
    const int BusyWaitsBeforeEscalating = 10;

    /// <summary>
    /// How long startup spends registering kernel projections before the rest are left to the background retries.
    /// </summary>
    static readonly TimeSpan _kernelProjectionRegistrationBudget = TimeSpan.FromMinutes(1);

    static readonly TimeSpan _initialRetryDelay = TimeSpan.FromSeconds(2);
    static readonly TimeSpan _roundDelay = TimeSpan.FromMinutes(1);
    static readonly TimeSpan _maxBusySiloDelay = TimeSpan.FromMinutes(1);

    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    readonly TimeSpan _jobRecoveryBudget = jobRecoveryBudget ?? TimeSpan.FromSeconds(30);
    readonly TimeSpan _busySiloWaitLimit = options.Value.Startup.BusySiloWaitLimit;

    /// <inheritdoc/>
    public void Participate(ISiloLifecycle lifecycle)
    {
        lifecycle.Subscribe(
            nameof(ChronicleServerStartupTask),
            ServiceLifecycleStage.Active,
            Execute,
            async cancellationToken =>
            {
                kernelProjectionRetries.Stop();
                await StopDeferredWork(cancellationToken);
            });
    }

    /// <summary>
    /// Determines whether an observer's activation is required for startup.
    /// </summary>
    /// <param name="identifier">The observer identifier.</param>
    /// <returns>Whether the observer must activate successfully.</returns>
    /// <remarks>
    /// Pattern capture is optional. Its subscription/recovery path begins the alert lifecycle, so neither
    /// rehydration nor alert bootstrap may turn capture activation into a required startup step.
    /// </remarks>
    static bool IsRequiredObserver(ObserverId identifier) => identifier != PatternCapture.ObserverIdentifier;

    static async Task<bool> HasPendingScheduledAppends(IEventStoreNamespaceStorage namespaceStorage, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            return await namespaceStorage.ScheduledAppends.GetNextDue().WaitAsync(token) is not null;
        }
        catch (ScheduledAppendsStorageNotSupported)
        {
            return false;
        }
    }

    async Task Execute(CancellationToken cancellationToken)
    {
        var started = _timeProvider.GetTimestamp();
        var phaseStarted = started;

        void CompletePhase(StartupMetrics.Phase phase)
        {
            var phaseDuration = _timeProvider.GetElapsedTime(phaseStarted);
            logger.StartupPhaseCompleted(StartupMetrics.GetPhaseName(phase), phaseDuration);
            startupMetrics?.RecordPhase(phase, phaseDuration);
            phaseStarted = _timeProvider.GetTimestamp();
        }

        // Everything between here and the end of this method decides whether this silo serves requests correctly, so
        // it is the only work readiness waits for. Anything that merely warms grains on other silos is deferred, see
        // StartDeferredWork: grains activate on first use and repair themselves, so deferring them delays work, not
        // correctness. A sibling that is busy must never be able to hold this silo out of the cluster.
        RefuseIncompatibleCluster();
        await RefuseMisplacedSystemData();
        await WarnAboutRetainedLegacySystemData();
        await (generationFloorAdmission ?? new GenerationFloorAdmission(storage)).Admit(cancellationToken);
        CompletePhase(StartupMetrics.Phase.Admission);

        Task Step(string step, Func<Task> action) => RunStep(step, action, cancellationToken);

        // Populate the local CLR map before any grain can deserialize system events.
        await Step("DiscoverAndRegisterSystemEventTypes", () => eventTypes.DiscoverAndRegister(EventStoreName.System));

        // Apply patches before other grains start
        await Step(nameof(IPatchRunner.ApplyPatches), () => ApplyPatches(cancellationToken));
        await Step("EnsureDefaultSystemNamespace", grainFactory.GetGrain<INamespaces>(EventStoreName.System).EnsureDefault);
        await Step("PrepareSystemJobsStorage", () => storage.GetEventStore(EventStoreName.System)
            .GetNamespace(EventStoreNamespaceName.Default).PrepareJobsStorage());

        // Register reactors for the system event store first, so ReactorsReactor can process EventStoreAdded/NamespaceAdded events
        await Step("DiscoverAndRegisterSystemReactors", () => reactors.DiscoverAndRegister(EventStoreName.System, EventStoreNamespaceName.Default, cancellationToken));
        CompletePhase(StartupMetrics.Phase.SystemEventStore);

        var allEventStores = await storage.GetEventStores().WaitAsync(cancellationToken);
        var eventStoresToServe = new List<EventStoreName>();

        // One shared budget: a sibling that cannot answer must not cost every store its own timeout.
        using var kernelProjectionBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        kernelProjectionBudget.CancelAfter(_kernelProjectionRegistrationBudget);
        foreach (var eventStore in allEventStores)
        {
            // A registry entry without a usable name cannot be addressed as a grain; starting it would stop the silo
            // from starting at all, so it is reported and left for an operator instead.
            if (eventStore is null || string.IsNullOrWhiteSpace(eventStore.Value))
            {
                logger.SkippingEventStoreWithoutAName();
                continue;
            }

            eventStoresToServe.Add(eventStore);

            // Kept: appends validate against the registered event types of this store.
            if (eventStore != EventStoreName.System)
            {
                await Step("DiscoverAndRegisterEventTypes", () => eventTypes.DiscoverAndRegister(eventStore));
            }

            // Kept, but bounded: the kernel's own read models and projections of this version are what the
            // Workbench and API read. A failure or an exhausted budget is handed to the background retries.
            await RegisterKernelProjections(eventStore, kernelProjectionBudget.Token, cancellationToken);
        }

        CompletePhase(StartupMetrics.Phase.EventStores);

        await RecoverPersistedJobs(eventStoresToServe, cancellationToken);
        CompletePhase(StartupMetrics.Phase.JobRecovery);

        await EnsureAdministrator(cancellationToken);
        if (federationRegistry is not null)
        {
            await Step(nameof(Cratis.Chronicle.Federation.IFederationRegistry.BootstrapFromConfiguration), federationRegistry.BootstrapFromConfiguration);
        }

        await Step(nameof(IAuthenticationService.EnsureBootstrapClients), authenticationService.EnsureBootstrapClients);
#if DEVELOPMENT
        await Step(nameof(IAuthenticationService.EnsureDefaultClientCredentials), authenticationService.EnsureDefaultClientCredentials);
#endif
        CompletePhase(StartupMetrics.Phase.Authentication);

        var duration = _timeProvider.GetElapsedTime(started);
        logger.StartupCompleted(duration);
        startupMetrics?.RecordCompletion(duration);
        StartDeferredWork(eventStoresToServe);
    }

    async Task RehydrateNamespace(EventStoreName eventStore, EventStoreNamespaceName namespaceName, CancellationToken token)
    {
        // Deferred work runs in the background, so a step that cannot be completed - a sibling that is busy, a
        // timeout - fails the namespace and is retried by the next pass with a backoff, rather than waiting
        // in place. Nothing here can hold up readiness or stop the host.
        var namespaceStorage = storage.GetEventStore(eventStore).GetNamespace(namespaceName);
        var hasData = _namespacesWithPersistedState.ContainsKey((eventStore, namespaceName)) ||
            await namespaceStorage.HasPersistedState().WaitAsync(token);
        var needsJobRecovery = !_recoveredJobs.ContainsKey((eventStore, namespaceName));
        if (needsJobRecovery)
        {
            await namespaceStorage.PrepareJobsStorage().WaitAsync(token);
        }

        // Capture must be ready for the first append even in a namespace created before this restart.
        // There will be no new NamespaceAdded broadcast for an already registered namespace.
        try
        {
            await RunStep("SubscribePatternCapture", () => patternCapture.Subscribe(eventStore, namespaceName), token, maxRounds: 1, waitForBusySilos: false);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            // Analytics must not fail the Active lifecycle stage. The event log reconciles a missed
            // subscription on its timer, including namespaces whose first append happens after startup.
            logger.FailedSubscribingPatternCapture(exception, eventStore, namespaceName);
        }

        await RehydrateOccurrences(eventStore, namespaceName, token);
        await PruneOrphanedRecommendations(eventStore, namespaceName, token);

        if (!hasData)
        {
            // There are no persisted jobs, application observers or event sequences to rehydrate.
            return;
        }

        try
        {
            if (await HasPendingScheduledAppends(namespaceStorage, token))
            {
                token.ThrowIfCancellationRequested();
                await ScheduledAppendsKey.Resolve(grainFactory, eventStore, namespaceName).Wake().WaitAsync(token);
            }
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            // A failing delivery must not hold back the rest of the namespace. Wake installs its reminder before it
            // delivers, so the reminder retries the delivery.
            logger.FailedWakingScheduledAppends(exception, eventStore, namespaceName);
        }

        await reactors.DiscoverAndRegister(eventStore, namespaceName, token).WaitAsync(token);

        if (needsJobRecovery)
        {
            await grainFactory.GetJobsManager(eventStore, namespaceName).Rehydrate().WaitAsync(token);
        }

        await grainFactory.GetEventSequences(eventStore, namespaceName).Rehydrate().WaitAsync(token);
        await RehydrateReducerAndReactorObservers(eventStore, namespaceName).WaitAsync(token);
        await BootstrapObserverAlerts(eventStore, namespaceName).WaitAsync(token);
    }

    async Task PruneOrphanedRecommendations(EventStoreName eventStore, EventStoreNamespaceName namespaceName, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            var eventStoreStorage = storage.GetEventStore(eventStore);
            var cutoff = _timeProvider.GetUtcNow() - TimeSpan.FromHours(OrphanGracePeriodHours);
            var count = await OrphanedRecommendations.Prune(eventStoreStorage, eventStoreStorage.GetNamespace(namespaceName), cutoff).WaitAsync(token);
            if (count > 0)
            {
                logger.PrunedOrphanedRecommendations(eventStore, namespaceName, count);
            }
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            // Hygiene is best effort. A later startup can retry without delaying this silo's readiness.
            logger.PruningOrphanedRecommendationsFailed(exception, eventStore, namespaceName);
        }
    }

    /// <summary>
    /// Stops the silo when the cluster holds a release it can never exchange grain calls with.
    /// </summary>
    /// <remarks>
    /// Without this the silo goes on to call grains on the other release, and the failure shows up as a crash loop and
    /// thousands of grain errors on both sides instead of a reason (#5666).
    /// </remarks>
    /// <exception cref="IncompatibleClusterRelease">The cluster holds a release across a boundary.</exception>
    void RefuseIncompatibleCluster()
    {
        var local = Cratis.Chronicle.Sys.KernelVersion.Current;
        if (!Cratis.Chronicle.Sys.KernelVersion.IsKnown(local))
        {
            return;
        }

        var incompatible = clusterReleases.FindIncompatible(local);
        if (incompatible.Count == 0)
        {
            return;
        }

        logger.StartupRefusedBecauseOfIncompatibleRelease(local.ToString(), clusterReleases.Summarize().ToString());
        throw new IncompatibleClusterRelease(local, incompatible);
    }

    /// <summary>
    /// Refuses to start when the System event store's data sits under the name this kernel is not configured to use.
    /// </summary>
    /// <remarks>
    /// Starting anyway would create a fresh administrator roster in an empty store and fail with a message that
    /// does not say the databases were renamed (#5690).
    /// </remarks>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="SystemEventStoreDataMisplaced">The data is under the other name.</exception>
    async Task RefuseMisplacedSystemData()
    {
        var misplaced = await storage.FindMisplacedSystemEventStoreData();
        if (string.IsNullOrWhiteSpace(misplaced))
        {
            return;
        }

        logger.StartupRefusedBecauseSystemDataIsMisplaced(misplaced);
        throw new SystemEventStoreDataMisplaced(misplaced);
    }

    /// <summary>
    /// Warns, on every start, about System event store databases left behind under their previous name.
    /// </summary>
    /// <remarks>
    /// The move that left them ran once, as a patch, so its own warning is not repeated. They are harmless to the
    /// running kernel and only an operator with more rights than the kernel can remove them, so this never stops startup.
    /// </remarks>
    /// <returns>Awaitable task.</returns>
    async Task WarnAboutRetainedLegacySystemData()
    {
        var retained = await storage.FindRetainedLegacySystemEventStoreData();
        if (!string.IsNullOrWhiteSpace(retained))
        {
            logger.LegacySystemDataRetained(retained);
        }
    }

    async Task RegisterKernelProjections(EventStoreName eventStore, CancellationToken budget, CancellationToken cancellationToken)
    {
        var registered = false;
        if (!budget.IsCancellationRequested)
        {
            try
            {
                registered = await TryRunStep("DiscoverAndRegisterKernelProjections", () => kernelProjections.DiscoverAndRegister(eventStore), budget);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // The budget ran out; the retries own it from here.
            }
        }

        if (!registered)
        {
            logger.DeferringKernelProjectionRegistration(eventStore, MaxAttempts);
            kernelProjectionRetries.Defer(eventStore);
        }
    }

    /// <summary>
    /// Applies pending patches. A refused constraint reindex leaves its index as it was before the patch, and a statistics recount
    /// that could not be started leaves the totals as they were; retrying on the next start avoids a crash loop when the refusal persists.
    /// </summary>
    /// <param name="cancellationToken">The startup cancellation token.</param>
    /// <returns>A task that completes when the patching attempt ends.</returns>
    async Task ApplyPatches(CancellationToken cancellationToken)
    {
        try
        {
            await patchRunner.ApplyPatches(cancellationToken);
        }
        catch (PatchManagerCouldNotRelocate)
        {
            logger.PatchManagerCouldNotRelocate(Cratis.Chronicle.Sys.KernelVersion.Current.ToString(), clusterReleases.Summarize().ToString());
            throw;
        }
        catch (Exception exception) when (exception is Cratis.Chronicle.Patches.ConstraintReindexNotAdmitted or Cratis.Chronicle.Patches.EventStatisticsRecountNotStarted)
        {
            logger.PatchingLeftPending(exception);
        }
    }

    async Task EnsureAdministrator(CancellationToken cancellationToken)
    {
        if (storeEntitlementsCache is not null) await RunStep(nameof(storeEntitlementsCache.Load), storeEntitlementsCache.Load, cancellationToken);
        await RunStep(nameof(IAuthenticationService.EnsureDefaultAdminUser), authenticationService.EnsureDefaultAdminUser, cancellationToken);
        await RunStep(nameof(Cratis.Chronicle.Security.IAdministratorRoster.EnsureAdministratorPrivilege), () => grainFactory.GetGrain<Cratis.Chronicle.Security.IAdministratorRoster>(Cratis.Chronicle.Concepts.Security.AdministratorRoster.Key).EnsureAdministratorPrivilege(), cancellationToken);
    }

    /// <summary>
    /// Runs one startup step, riding out a sibling silo that has not stabilized yet.
    /// </summary>
    /// <param name="step">The name of the step, for the operator reading the log.</param>
    /// <param name="action">The work to perform.</param>
    /// <param name="cancellationToken">Token for cancelling startup and retry backoff.</param>
    /// <param name="maxRounds">How many rounds of attempts are made before the host is failed.</param>
    /// <param name="waitForBusySilos">Whether a timeout against a silo that is up is waited out instead of counted as an attempt.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Only the failures <see cref="SiblingSiloInstability.IsTransient"/> or the registered
    /// <see cref="IStorageErrorClassifier"/> recognize are retried. Anything else - and anything
    /// still failing once the budget is spent - propagates, so a genuine defect still fails the
    /// host on startup rather than being started around.
    /// <para>
    /// A timeout against this silo itself, or against a sibling the cluster reports as active, is not
    /// part of that budget: the target is there and busy catching up, and terminating the process only
    /// restarts the same backlog (#5676). The step waits for it with a capped backoff, keeping the silo
    /// running and not ready, and says so in the log every time.
    /// </para>
    /// <para>
    /// A grain that never answers - a deadlock, or storage that hangs - times out the same way, so the wait is
    /// bounded by <see cref="Cratis.Chronicle.Configuration.Startup.BusySiloWaitLimit"/>, measured from the step's
    /// first such timeout. Once it is spent the step fails as any exhausted step does: a Critical log and a failed host.
    /// </para>
    /// </remarks>
    async Task RunStep(string step, Func<Task> action, CancellationToken cancellationToken, int maxRounds = MaxRounds, bool waitForBusySilos = true) =>
        await TryRunStep(step, action, cancellationToken, failOnExhaustion: true, maxRounds, waitForBusySilos);

    async Task<bool> TryRunStep(string step, Func<Task> action, CancellationToken cancellationToken, bool failOnExhaustion = false, int maxRounds = MaxRounds, bool waitForBusySilos = false)
    {
        var delay = _initialRetryDelay;
        var busyDelay = _initialRetryDelay;
        var busyWaits = 0;
        var busySince = 0L;
        var round = 1;
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await action().WaitAsync(cancellationToken);
                return true;
            }
            catch (Exception exception) when (waitForBusySilos && busySilos.FindBusySilo(exception) is { } busySilo)
            {
                if (busyWaits == 0)
                {
                    busySince = _timeProvider.GetTimestamp();
                }

                busyWaits++;
                var waited = _timeProvider.GetElapsedTime(busySince);
                if (waited >= _busySiloWaitLimit)
                {
                    logger.StartupStepGaveUpWaitingForBusySilo(exception, step, busySilo.Address, busyWaits, waited, _busySiloWaitLimit);
                    throw;
                }

                LogWaitingForBusySilo(exception, step, busySilo, busyDelay, busyWaits, waited);
                await Task.Delay(busyDelay, _timeProvider, cancellationToken);
                busyDelay = busyDelay * 2 < _maxBusySiloDelay ? busyDelay * 2 : _maxBusySiloDelay;

                // Waiting for a busy silo is not an attempt at the step.
                attempt--;
            }
            catch (Exception exception) when (IsTransient(exception) && attempt < MaxAttempts)
            {
                logger.RetryingStartupStep(exception, step, attempt, MaxAttempts, delay);
                await Task.Delay(delay, _timeProvider, cancellationToken);
                delay += delay;
            }
            catch (Exception exception) when (IsTransient(exception))
            {
                if (!failOnExhaustion) return false;
                if (round < maxRounds)
                {
                    logger.StartupStepStillFailing(exception, step, MaxAttempts, _roundDelay, round, maxRounds);
                    await Task.Delay(_roundDelay, _timeProvider, cancellationToken);
                    round++;
                    attempt = 0;
                    delay = _initialRetryDelay;
                    continue;
                }

                logger.StartupStepExhaustedRetries(exception, step, MaxAttempts, maxRounds);
                throw;
            }
            catch (Exception exception) when (IncompatibleSiloRelease.IsLikely(exception))
            {
                logger.StartupStepReachedIncompatibleSilo(exception, step, Cratis.Chronicle.Sys.KernelVersion.Current.ToString(), clusterReleases.Summarize().ToString());
                throw;
            }
        }
    }

    bool IsTransient(Exception exception) => SiblingSiloInstability.IsTransient(exception) || storageErrorClassifier.IsTransient(exception);

    void LogWaitingForBusySilo(Exception exception, string step, BusySilo busySilo, TimeSpan delay, int waits, TimeSpan waited)
    {
        var escalate = waits > BusyWaitsBeforeEscalating;

        // The same timeout and stack repeat on every wait; carrying them on the first wait and on escalation is enough.
        var detail = waits == 1 || waits == BusyWaitsBeforeEscalating + 1 ? exception : null;
        switch ((busySilo.IsThisSilo, escalate))
        {
            case (true, false):
                logger.StartupStepWaitingForThisSilo(detail, step, busySilo.Address, delay, waits, waited);
                break;
            case (true, true):
                logger.StartupStepStillWaitingForThisSilo(detail, step, busySilo.Address, delay, waits, waited);
                break;
            case (false, false):
                logger.StartupStepWaitingForBusySibling(detail, step, busySilo.Address, delay, waits, waited);
                break;
            default:
                logger.StartupStepStillWaitingForBusySibling(detail, step, busySilo.Address, delay, waits, waited);
                break;
        }
    }

    /// <summary>
    /// Registers the persisted projection definitions for an event store with the local silo.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the definitions belong to.</param>
    /// <param name="projectionDefinitions">The persisted <see cref="ProjectionDefinition"/> instances to register.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// This call is the most expensive one in <see cref="Execute"/>, because registering fans out a
    /// subscribe across every observer in the store rather than doing the work of a single grain -
    /// a production store was observed fanning out to 782 of them inside one call. Since the whole
    /// fan-out has to answer within Orleans' one response timeout, the budget effectively shrinks as
    /// a store grows, and the call is therefore the likeliest in the task to exceed it. It must go
    /// through <see cref="RunStep"/> for the same reason every other call here does: an unhandled
    /// timeout terminates the host, and a host that cannot start cannot start on the next attempt
    /// either, so the store stays down until someone intervenes.
    /// </remarks>
    async Task RegisterPersistedProjectionDefinitions(EventStoreName eventStore, IEnumerable<ProjectionDefinition> projectionDefinitions)
    {
        var result = await projectionsServiceClient.Register(eventStore, projectionDefinitions);
        if (result.TryGetError(out var error))
        {
            foreach (var (identifier, failure) in error.Failures)
            {
                logger.FailedRegisteringPersistedProjectionDefinition(failure, identifier);
            }
        }
    }

    async Task RehydrateOccurrences(EventStoreName eventStore, EventStoreNamespaceName? namespaceName, CancellationToken cancellationToken)
    {
        // Occurrences are independent of event-log data. Discover only unfinished triggers, cap
        // wake-up fan-out, and bound each scope so a slow store cannot prevent the host starting.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            var store = storage.GetEventStore(eventStore);
            var occurrences = namespaceName is null ? store.Occurrences : store.GetNamespace(namespaceName).Occurrences;
            await OccurrenceRecovery.Rehydrate(grainFactory, occurrences, eventStore, namespaceName?.Value, logger, deadline.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Previously recorded work has reminders; a failing namespace must not block others.
            logger.FailedRehydratingOccurrences(exception, eventStore, namespaceName);
        }
    }

    async Task BootstrapObserverAlerts(EventStoreName eventStore, EventStoreNamespaceName namespaceName)
    {
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var definitions = (await eventStoreStorage.Observers.GetAll()).ToDictionary(_ => _.Identifier);
        var states = await eventStoreStorage.GetNamespace(namespaceName).Observers.GetAll();
        var alreadyRehydrated = (await eventStoreStorage.Reducers.GetAll()).Select(_ => (ObserverId)_.Identifier.Value)
            .Concat((await eventStoreStorage.Reactors.GetAll()).Select(_ => (ObserverId)_.Identifier.Value)).ToHashSet();
        foreach (var state in states.Where(_ => IsRequiredObserver(_.Identifier) && !alreadyRehydrated.Contains(_.Identifier)))
        {
            if (!definitions.TryGetValue(state.Identifier, out var definition))
            {
                // Initialized orphans already have key-specific reminders. A legacy record without any definition
                // has no trustworthy event-sequence identity; guessing Log could activate a second writer of it.
                if (state.AlertLifecycleId == Guid.Empty)
                {
                    logger.CannotBootstrapObserverAlerts(state.Identifier, eventStore, namespaceName);
                }

                continue;
            }

            await grainFactory.GetGrain<IObserver>(new ObserverKey(state.Identifier, eventStore, namespaceName, definition.EventSequenceId)).Ensure();
        }
    }

    async Task RehydrateReducerAndReactorObservers(EventStoreName eventStore, EventStoreNamespaceName namespaceName)
    {
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var namespaceStorage = eventStoreStorage.GetNamespace(namespaceName);
        var knownObserverIds = (await namespaceStorage.Observers.GetAll()).Select(_ => _.Identifier).ToHashSet();
        var reducerDefinitions = await eventStoreStorage.Reducers.GetAll();
        var reactorDefinitions = await eventStoreStorage.Reactors.GetAll();

        var reducerObserverKeys = reducerDefinitions
            .Where(_ => knownObserverIds.Contains(_.Identifier))
            .Select(_ => new ObserverKey(_.Identifier, eventStore, namespaceName, _.EventSequenceId));

        var reactorObserverKeys = reactorDefinitions
            .Where(_ => IsRequiredObserver(_.Identifier) && knownObserverIds.Contains(_.Identifier))
            .Select(_ => new ObserverKey(_.Identifier, eventStore, namespaceName, _.EventSequenceId));
        var observerKeys = reducerObserverKeys.Concat(reactorObserverKeys).Distinct().ToArray();

        // A store can hold thousands of observers, and activating them all at once starves the silo's own calls (#4068, #5676).
        // The failure of any one still fails the step, as it did when they were awaited together.
        await Parallel.ForEachAsync(
            observerKeys,
            new ParallelOptions { MaxDegreeOfParallelism = MaxConcurrentObserverActivations },
            async (key, _) => await grainFactory.GetGrain<IObserver>(key).Ensure());
    }
}
