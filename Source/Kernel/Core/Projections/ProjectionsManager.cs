// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.DeclarationLanguage;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Projections;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.BroadcastChannel;
using Orleans.Providers;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjectionsManager"/>.
/// </summary>
/// <param name="projectionFactory"><see cref="IProjectionFactory"/> for creating projections.</param>
/// <param name="projectionsService"><see cref="IProjectionsServiceClient"/> for managing projections.</param>
/// <param name="projectionDefinitionComparer"><see cref="IProjectionDefinitionComparer"/> for comparing incoming definitions against the registered ones.</param>
/// <param name="languageService"><see cref="Generator"/> for generating projection declaration language strings.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing storage.</param>
/// <param name="provenance">The database provenance coordinator.</param>
/// <param name="localSiloDetails"><see cref="ILocalSiloDetails"/> for getting the local silo details.</param>
/// <param name="clusterMembership"><see cref="IClusterMembershipService"/> for noticing silos that leave the cluster.</param>
/// <param name="subscriptionThrottle">Host-wide projection subscription admission.</param>
/// <param name="logger">The logger.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/> for the registration subscribe budget and subscription repair cooldown. Defaults to the system clock.</param>
/// <param name="dormantObservers">The <see cref="IDormantObservers"/> that tells whether a projection's observer is dormant, and so subscribed, without waking it.</param>
/// <param name="options">The <see cref="ChronicleOptions"/> for registration admission and retirement.</param>
/// <param name="telemetry">The optional registration metrics recorder.</param>
[ImplicitChannelSubscription]
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.ProjectionsManager)]
public partial class ProjectionsManager(
    IProjectionFactory projectionFactory,
    IProjectionsServiceClient projectionsService,
    IProjectionDefinitionComparer projectionDefinitionComparer,
    ILanguageService languageService,
    IStorage storage,
    IReadModelSinkProvenance provenance,
    ILocalSiloDetails localSiloDetails,
    IClusterMembershipService clusterMembership,
    ISubscriptionAdmission subscriptionThrottle,
    ILogger<ProjectionsManager> logger,
    TimeProvider? timeProvider = null,
    IDormantObservers? dormantObservers = null,
    IOptions<ChronicleOptions>? options = null,
    IRegistrationTelemetry? telemetry = null) : Grain<ProjectionsManagerState>, IProjectionsManager, IOnBroadcastChannelSubscribed, IDisposable
{
    /// <summary>
    /// How long a registration waits for its subscribe fan-out before handing what is left to the background repair.
    /// </summary>
    /// <remarks>
    /// This grain is non-reentrant, so a registration holds its turn - and every other registration queues behind it,
    /// including the kernel's own startup registration - for as long as it waits. A client registering a large artifact
    /// set into a store with many namespaces fans out over definitions x namespaces (171 x 37 in production), which
    /// outlasts Orleans' 30 second response timeout. Its caller then times out and retries, and the queue of retries
    /// kept the host from starting. Bounding the wait keeps the turn short: whatever is not subscribed in time is
    /// subscribed by <see cref="ResubscribeMissingProjections"/>, which already repairs any definition x namespace
    /// pair missing from <see cref="_subscribed"/>. Well under the response timeout, to leave room for what a
    /// registration does before and after the fan-out.
    /// </remarks>
    internal static readonly TimeSpan RegistrationSubscribeBudget = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How long after a successful registration an identical one is answered without repeating the work.
    /// </summary>
    /// <remarks>
    /// A kernel restart leaves hundreds of identical registrations queued on this non-reentrant grain: every replica of
    /// a client, and each of its retries, registers the same set while the kernel is not answering, and the grain keeps
    /// running requests whose sender has long given up. Each one used to spend a store lookup per definition just to
    /// conclude nothing changed, so the backlog outlived the response timeout and fed the retries that built it. Well
    /// inside the background repair period, so a registration that is genuinely wanted again after a while still runs.
    /// </remarks>
    internal static readonly TimeSpan IdenticalRegistrationWindow = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How many definitions are compared with their stored versions at the same time.
    /// </summary>
    const int ChangeDetectionConcurrency = 16;

    /// <summary>
    /// How many recommendations for ignored registrations are added at the same time.
    /// </summary>
    const int IgnoredRegistrationRecommendationConcurrency = 16;

    /// <summary>
    /// The most changed definitions a registration names in the log.
    /// </summary>
    const int MaxChangedDefinitionsLogged = 25;

    /// <summary>
    /// The start of the reason given when the version is the only thing that differs from what is registered.
    /// </summary>
    const string VersionChangeReasonPrefix = "version ";

    /// <summary>
    /// Cancels only activation-local queue waits, not already-admitted remote work.
    /// </summary>
    /// <remarks>
    /// Managed lifetime avoids disposing the source while queued continuations still use its token.
    /// No wait handle is used.
    /// </remarks>
    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "No wait handle is used; queued continuations may still read the activation token after disposal.")]
    readonly CancellationTokenSource _subscriptionCancellation = new();

    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;

    /// <summary>
    /// The definition x namespace pairs a registration meant to subscribe and, if the observer was retired, revive,
    /// but ran out of budget for. The repair pass revives them instead of skipping the retired observer.
    /// </summary>
    readonly ConcurrentDictionary<(ProjectionId Projection, EventStoreNamespaceName Namespace), byte> _pendingRevival = new();

    /// <summary>
    /// The definition x namespace pairs whose observer may have been left with the event types of a definition that
    /// was replaced while it subscribed. The repair pass subscribes them afresh instead of trusting an established
    /// subscription. Unlike <see cref="_pendingRevival"/> it carries no permission to revive a retired observer.
    /// </summary>
    readonly ConcurrentDictionary<(ProjectionId Projection, EventStoreNamespaceName Namespace), byte> _owedResubscribe = new();

    /// <summary>
    /// An activation-local hint, never proof that the observer still has its subscription.
    /// </summary>
    readonly ConcurrentDictionary<(ProjectionId Projection, EventStoreNamespaceName Namespace), byte> _subscribed = new();
    readonly Dictionary<EventStoreNamespaceName, Task> _namespaceSubscriptions = new();
    readonly HashSet<EventStoreNamespaceName> _namespaceReruns = [];
    readonly HashSet<Task> _subscriptionPasses = [];
    readonly HashSet<ProjectionId> _removingProjections = [];
    readonly ConcurrentDictionary<ProjectionId, Lazy<Task>> _projectionDefinitions = new();
    readonly Dictionary<ProjectionId, ProjectionDefinition> _registeringDefinitions = new();
    readonly RegistrationQueue _registrationQueue = CreateRegistrationQueue(options?.Value?.Registration ?? new(), timeProvider ?? TimeProvider.System);
    readonly bool _claimBasedRetirement = options?.Value?.Registration.ClaimBasedRetirement ?? false;
    readonly ConcurrentDictionary<string, byte> _abandonedRegistrations = new();
    readonly HashSet<IgnoredRegistration> _recordedIgnoredRegistrations = [];

    /// <summary>
    /// The projections whose recorded registrant failed to apply or to be stored, which no full set may retire until it is stored.
    /// </summary>
    readonly HashSet<string> _unconfirmedRegistrants = [];
    bool _resubscribeRunning;
    DateTimeOffset? _registrationSubscribeDeadline;
    bool _resubscribeRequested;
    Dictionary<ProjectionId, string> _changeReasons = [];
    string? _lastRegistrationSignature;

    /// <summary>
    /// The registrants known to be stored, which can trail <see cref="ProjectionsManagerState.Registrants"/> after a failed or partial write.
    /// </summary>
    Dictionary<string, string> _persistedRegistrants = [];
    DateTimeOffset _lastRegistrationCompletedAt;
    HashSet<EventStoreNamespaceName>? _registrationNamespaces;
    bool _skippedWhileRegistering;

    EventStoreName _eventStoreName = EventStoreName.NotSet;
    IGrainTimer? _subscribeTimer;
    IGrainTimer? _resubscribeTimer;

    /// <inheritdoc/>
    public Task Ensure() => Task.CompletedTask;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _eventStoreName = this.GetPrimaryKeyString();
        if (_claimBasedRetirement)
        {
            _persistedRegistrants = new Dictionary<string, string>(State.Registrants);
        }
        else
        {
            await storage.GetEventStore(_eventStoreName).Projections.ClearRegistrants();
        }

        WatchForSiloDepartures();
        ScheduleSetDefinitionAndSubscribe();
    }

    /// <inheritdoc/>
    public override async Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        await _subscriptionCancellation.CancelAsync();
        Dispose();
        await base.OnDeactivateAsync(reason, cancellationToken);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscriptionCancellation.Cancel();
        _subscribeTimer?.Dispose();
        _subscribeTimer = null;
        _resubscribeTimer?.Dispose();
        _resubscribeTimer = null;
        _siloDepartureTimer?.Dispose();
        _siloDepartureTimer = null;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Runs interleaved, and only touches the table of registrations in flight: the work itself is queued on the
    /// grain's ordinary serialized path by the first caller, and every identical registration that arrives before it
    /// finishes waits for that one instead of queueing behind it. A registration that repeats one that just completed
    /// is answered here without being queued at all: queued, it would wait behind subscription and recovery work in
    /// this non-reentrant grain only to find there is nothing to do, and the caller's retry of the timeout it caused
    /// would lengthen the queue further (#5688).
    /// </remarks>
    public async Task RegisterShared(string signature, IEnumerable<ProjectionDefinition> definitions, ProjectionOwner? fullSetOwner = null, string? registrant = null, string? version = null, GrainCancellationToken? cancellation = null)
    {
        var route = RegistrationRoute.For(RegistrationKind.Projections);
        var clientTelemetry = ClientTelemetry(route);
        var caller = cancellation?.CancellationToken ?? CancellationToken.None;
        if (_registrationQueue.TryJoin(signature, caller, out var inFlight))
        {
            logger.JoiningRegistrationInFlight(_eventStoreName, registrant ?? string.Empty);
            clientTelemetry?.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Joined);
            await inFlight;
            return;
        }

        IReadOnlyList<ProjectionDefinition> submitted;
        bool repeat;
        try
        {
            submitted = definitions as IReadOnlyList<ProjectionDefinition> ?? [.. definitions];
            repeat = await IsRepeatOfRecentRegistration(signature, submitted);
        }
        catch
        {
            clientTelemetry?.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Failed);
            throw;
        }

        if (repeat)
        {
            logger.SkippingRepeatedRegistration(_eventStoreName, registrant ?? string.Empty, submitted.Count);
            clientTelemetry?.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Ignored);
            return;
        }

        await QueueSharedRegistration(signature, new(submitted, fullSetOwner, registrant, version), route, caller);
    }

    /// <inheritdoc/>
    public async Task Register(IEnumerable<ProjectionDefinition> definitions, ProjectionOwner? fullSetOwner = null, string? registrant = null, string? version = null)
    {
        var route = RegistrationRoute.For(RegistrationKind.Projections);
        var clientTelemetry = ClientTelemetry(route);
        KernelRegistrationOutcome outcome;
        try
        {
            var submitted = definitions as IReadOnlyList<ProjectionDefinition> ?? [.. definitions];
            outcome = await RegisterForRoute(new(submitted, fullSetOwner, registrant, version), route);
        }
        catch
        {
            clientTelemetry?.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Failed);
            throw;
        }

        clientTelemetry?.Outcome(RegistrationKind.Projections, outcome);
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionDefinition>> GetProjectionDefinitions() => Task.FromResult(State.Projections);

    /// <inheritdoc/>
    public async Task<ProjectionDefinition?> GetStoredProjectionDefinition(ProjectionId identifier)
    {
        var definitions = storage.GetEventStore(_eventStoreName).Projections;
        return await definitions.Has(identifier) ? await definitions.Get(identifier) : null;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ProjectionWithDeclaration>> GetProjectionDeclarations()
    {
        var readModelDefinitions = await GrainFactory.GetGrain<IReadModelsManager>(_eventStoreName).GetDefinitions();
        return State.Projections
            .Select(definition =>
            {
                var readModel = readModelDefinitions.SingleOrDefault(rm => rm.Identifier == definition.ReadModel);
                if (readModel is null)
                {
                    logger.MissingReadModelDefinitionForProjection(definition.Identifier, definition.ReadModel);
                    return null;
                }

                try
                {
                    return new ProjectionWithDeclaration(
                        definition.Identifier,
                        readModel.ContainerName,
                        languageService.Generate(definition, readModel));
                }
                catch (UnexpressibleProjectionDefinition ex)
                {
                    // Listed without a declaration rather than left out, so the projection stays visible with the reason.
                    logger.DeclarationNotExpressible(definition.Identifier, ex);
                    return new ProjectionWithDeclaration(
                        definition.Identifier,
                        readModel.ContainerName,
                        new ProjectionDeclaration(string.Empty),
                        ex.Reason);
                }
            })
            .Where(_ => _ is not null)
            .Select(_ => _!)
            .ToArray();
    }

    /// <inheritdoc/>
    public Task OnSubscribed(IBroadcastChannelSubscription streamSubscription)
    {
        var eventStore = streamSubscription.ChannelId.GetKeyAsString();
        if (_eventStoreName != eventStore) return Task.CompletedTask;

        streamSubscription.Attach<NamespaceAdded>(OnNamespaceAdded, OnError);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Creates the queue that bounds how many registrations are applied at once.
    /// </summary>
    /// <param name="options">The registration options.</param>
    /// <param name="clock">The clock the queue age is measured against.</param>
    /// <returns>The <see cref="RegistrationQueue"/>.</returns>
    internal static RegistrationQueue CreateRegistrationQueue(Registration options, TimeProvider clock) =>
        new(
            Math.Max(1, options.MaxConcurrentRegistrations),
            TimeSpan.FromSeconds(Math.Max(1, options.MaxQueueAgeSeconds)),
            TimeSpan.FromSeconds(Math.Max(1, options.BusyRetryAfterSeconds)),
            clock);

    static RegistrationTelemetry.PhaseName MetricPhase(RegistrationPhase phase) => phase switch
    {
        RegistrationPhase.Detecting => RegistrationTelemetry.PhaseName.Detecting,
        RegistrationPhase.Engine => RegistrationTelemetry.PhaseName.Engine,
        RegistrationPhase.Subscribing => RegistrationTelemetry.PhaseName.Subscribing,
        _ => RegistrationTelemetry.PhaseName.Retiring
    };

    static async Task<ProjectionDefinition?> RefreshDefinition(IProjectionDefinitionsStorage definitions, ProjectionId id)
    {
        try
        {
            return await definitions.FindOrDefault(id);
        }
        catch (NotSupportedException)
        {
            // A provider that cannot report its stored definition says so; any other failure, cancellation included, is the caller's.
            return await definitions.Has(id) ? await definitions.Get(id) : null;
        }
    }

    List<ProjectionDefinition> FilterUnsupportedKernelDefinitions(List<ProjectionDefinition> definitions)
    {
        var unsupported = definitions.Where(definition => definition.Owner == ProjectionOwner.Kernel && definition.Scope == ProjectionScope.Global).ToArray();
        foreach (var definition in unsupported)
        {
            logger.IgnoringGlobalKernelRegistration(_eventStoreName, definition.Identifier, definition.Scope);
        }

        // Retirement must use the filtered set too: an old silo still includes the global definition in its full set.
        return definitions.Except(unsupported).ToList();
    }

    IRegistrationTelemetry? ClientTelemetry(RegistrationRoute.Origin route) =>
        route == RegistrationRoute.Origin.Client ? telemetry : null;

    async Task QueueSharedRegistration(string signature, ProjectionRegistrationSubmission submission, RegistrationRoute.Origin route, CancellationToken caller)
    {
        var clientTelemetry = ClientTelemetry(route);

        // Another identical registration may have started while checking for a recent repeat. The queue joins it.
        _abandonedRegistrations.TryRemove(signature, out _);
        var completion = _registrationQueue.Run(signature, flight => LeadSharedRegistration(signature, submission, route, flight), caller, out var joined);
        if (joined)
        {
            clientTelemetry?.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Joined);
        }

        try
        {
            await completion;
        }
        catch (RegistrationBusyException) when (!joined)
        {
            clientTelemetry?.Outcome(RegistrationKind.Projections, KernelRegistrationOutcome.Refused);
            throw;
        }
    }

    async Task<KernelRegistrationOutcome> RegisterForRoute(ProjectionRegistrationSubmission submission, RegistrationRoute.Origin route)
    {
        var (submitted, fullSetOwner, registrant, version) = submission;
        var signature = TryComputeRegistrationSignature(submitted, fullSetOwner, registrant, version);
        if (signature is not null && _abandonedRegistrations.TryRemove(signature, out _))
        {
            logger.SkippingAbandonedRegistration(_eventStoreName, registrant ?? string.Empty, submitted.Count);
            return KernelRegistrationOutcome.Cancelled;
        }

        if (signature is not null && await IsRepeatOfRecentRegistration(signature, submitted))
        {
            logger.SkippingRepeatedRegistration(_eventStoreName, registrant ?? string.Empty, submitted.Count);
            return KernelRegistrationOutcome.Ignored;
        }

        _lastRegistrationSignature = null;
        try
        {
            var changed = await RegisterDefinitions(submission, route);
            _lastRegistrationSignature = signature;
            _lastRegistrationCompletedAt = _clock.GetUtcNow();
            return changed ? KernelRegistrationOutcome.Applied : KernelRegistrationOutcome.Unchanged;
        }
        finally
        {
            EndAnnouncement();
        }
    }

    async Task<bool> RegisterDefinitions(ProjectionRegistrationSubmission submission, RegistrationRoute.Origin route)
    {
        CheckForDepartedSilos();
        var phaseTelemetry = route == RegistrationRoute.Origin.None ? null : telemetry;
        var timing = new RegistrationTiming(_clock, phaseTelemetry is not null);
        try
        {
            return await RegisterDefinitions(submission, timing);
        }
        finally
        {
            timing.Complete();
            logger.RegistrationTimings(_eventStoreName, submission.Registrant ?? string.Empty, timing.Definitions, timing.Changed, timing.Skipped, timing.Total.TotalMilliseconds, timing.Detecting.TotalMilliseconds, timing.Engine.TotalMilliseconds, timing.Subscribing.TotalMilliseconds, timing.Retiring.TotalMilliseconds);
            if (phaseTelemetry is not null)
            {
                foreach (var (phase, elapsed) in timing.EnteredPhases)
                {
                    phaseTelemetry.Phase(RegistrationKind.Projections, MetricPhase(phase), elapsed);
                }
            }
        }
    }

    async Task<bool> RegisterDefinitions(ProjectionRegistrationSubmission submission, RegistrationTiming timing)
    {
        var (definitions, fullSetOwner, registrant, version) = submission;
        timing.Enter(RegistrationPhase.Detecting);
        var namespaces = (await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll()).ToArray();
        var definitionList = FilterUnsupportedKernelDefinitions(StampWithVersion(definitions, version));
        _lastRegistrationSignature = null;
        _removingProjections.ExceptWith(definitionList.Select(definition => definition.Identifier));

        Announce(definitionList);

        // A client that reconnects or retries during a rolling deploy can still be the old version. What it registers
        // must neither replace what a newer version registered, nor retire what a newer version added.
        var olderThanStored = definitionList.Where(definition => IsOlderThanStored(definition, version)).ToList();
        if (olderThanStored.Count > 0)
        {
            await IgnoreOlderRegistrations(olderThanStored);
            definitionList = definitionList.Except(olderThanStored).ToList();
            Withdraw(olderThanStored);
        }

        if (fullSetOwner is not null && IsOlderThanAnyRetirableBy(fullSetOwner.Value, registrant, version))
        {
            logger.NotRetiringForOlderRegistration(fullSetOwner.Value, version!);
            fullSetOwner = null;
        }

        var failures = new Dictionary<ProjectionId, Exception>();
        var submittedDefinitions = definitionList;
        definitionList = await PreflightFlatKeys(submittedDefinitions, failures);
        Withdraw(submittedDefinitions.Where(definition => failures.ContainsKey(definition.Identifier)));
        var retainedDefinitions = PreserveRejectedMaterializations(submittedDefinitions, failures.Keys.ToHashSet());
        var registrantsChanged = RecordRegistrant(definitionList, registrant);

        // Same-version client replicas re-register identical definitions on every startup and reconnect. Handling
        // only what actually changed makes such a re-registration near-free, and because this grain is non-reentrant
        // it also collapses a queue of identical registrations: the first request does the work, every queued
        // duplicate compares equal against the registered state and returns immediately instead of repeating the
        // per-namespace fan-out. Without this, stacked retries kept the request queue from ever draining.
        timing.Definitions = definitionList.Count;
        var (changedDefinitions, versionOnlyDefinitions) = await GetChangedDefinitions(definitionList);
        var unchanged = definitionList.ExceptBy(changedDefinitions.Select(definition => definition.Identifier), definition => definition.Identifier).ToArray();
        var retired = (await GetRetiredDefinitions(unchanged)).ToArray();
        foreach (var definition in retired)
        {
            _changeReasons[definition.Identifier] = "observer retired";
        }

        changedDefinitions.AddRange(retired);

        // A definition that is retired needs the full path, which also records its new version.
        var retiredIdentifiers = retired.Select(definition => definition.Identifier).ToHashSet();
        versionOnlyDefinitions.RemoveAll(definition => retiredIdentifiers.Contains(definition.Identifier));
        timing.Changed = changedDefinitions.Count;
        LogWhatChanged(changedDefinitions);
        timing.Mark(RegistrationPhase.Detecting);

        KeepAnnounced(changedDefinitions);

        if (changedDefinitions.Count == 0)
        {
            logger.AllDefinitionsUnchanged();
            if (versionOnlyDefinitions.Count > 0)
            {
                await RecordVersionOnlyDefinitions(versionOnlyDefinitions, failures);
            }
            else if (registrantsChanged)
            {
                await WriteStateAsync();
            }
        }
        else
        {
            await RegisterChangedDefinitions(changedDefinitions, failures, timing);
            if (versionOnlyDefinitions.Count > 0)
            {
                await RecordVersionOnlyDefinitions(versionOnlyDefinitions, failures);
            }
        }

        await PersistRegistrants(definitionList, failures);

        // Existing namespaces are repaired off the registration turn: a whole-store pass can outlast
        // the caller's timeout. Changed definitions above and newly discovered namespaces below are
        // awaited; unrelated startup repair remains scheduled.
        ScheduleResubscribeProjectionsThatAreNotSubscribed();

        var retiredOrphans = false;
        if (fullSetOwner is not null)
        {
            timing.Enter(RegistrationPhase.Retiring);
            retiredOrphans = await RetireUnregisteredProjections(retainedDefinitions, fullSetOwner.Value, registrant, failures);
        }

        timing.Mark(RegistrationPhase.Retiring);

        if (failures.Count > 0)
        {
            throw new SomeProjectionDefinitionsFailedToRegister(_eventStoreName, failures);
        }

        // Only new namespaces belong to this registration's readiness obligation. Startup repair for
        // existing namespaces remains scheduled, preserving the bounded unchanged-registration path.
        if (_registrationNamespaces is not null)
        {
            await Task.WhenAll(namespaces.Where(namespaceName => !_registrationNamespaces.Contains(namespaceName)).Select(EnsureSubscribedIn));
        }

        _registrationNamespaces = namespaces.ToHashSet();
        return timing.Changed > 0 || versionOnlyDefinitions.Count > 0 || registrantsChanged || olderThanStored.Count > 0 || retiredOrphans;
    }

    /// <summary>
    /// Persists metadata-only changes directly in definition storage without waking the projection grains or the engine.
    /// </summary>
    /// <param name="definitions">The definitions whose only difference is the version.</param>
    /// <param name="failures">The registration failures to report to the caller.</param>
    /// <returns>Awaitable task.</returns>
    async Task RecordVersionOnlyDefinitions(List<ProjectionDefinition> definitions, Dictionary<ProjectionId, Exception> failures)
    {
        var definitionStorage = storage.GetEventStore(_eventStoreName).Projections;
        var stored = State.Projections.ToDictionary(definition => definition.Identifier);
        using var gate = new SemaphoreSlim(ChangeDetectionConcurrency);
        var results = await Task.WhenAll(definitions.Select(async definition =>
        {
            await gate.WaitAsync();
            try
            {
                var previous = stored[definition.Identifier];
                var applied = await definitionStorage.TrySetVersion(definition.Identifier, previous.Version, definition.Version);
                var current = applied
                    ? previous with { Version = definition.Version }
                    : await RefreshDefinition(definitionStorage, definition.Identifier);
                return (definition.Identifier, Applied: applied, Current: current);
            }
            finally
            {
                gate.Release();
            }
        }));

        foreach (var result in results)
        {
            _projectionDefinitions.TryRemove(result.Identifier, out _);
            if (!result.Applied)
            {
                failures[result.Identifier] = new ProjectionVersionChangedConcurrently(result.Identifier);
            }
        }

        var removed = results.Where(result => result.Current is null).Select(result => result.Identifier).ToHashSet();
        if (removed.Count > 0)
        {
            State.Projections = State.Projections.Where(definition => !removed.Contains(definition.Identifier)).ToList();
        }

        // Merge only successes and the authoritative refreshes for conflicts; never the rejected submission.
        MergeIntoState(results.Select(result => result.Current).OfType<ProjectionDefinition>());
        logger.RecordedVersionWithoutRegistering(results.Count(result => result.Applied));
        await WriteStateAsync();
    }

    async Task RegisterChangedDefinitions(List<ProjectionDefinition> changedDefinitions, Dictionary<ProjectionId, Exception> failures, RegistrationTiming timing)
    {
        logger.RegisteringChangedDefinitions(changedDefinitions.Count);
        timing.Enter(RegistrationPhase.Engine);
        var acceptedByEngine = await RegisterWithEngine(changedDefinitions, failures);
        timing.Mark(RegistrationPhase.Engine);

        // Subscribe projections immediately so that seeded events appended after registration
        // are not missed due to the asynchronous timer-based subscription scheduling
        _registrationSubscribeDeadline = _clock.GetUtcNow() + RegistrationSubscribeBudget;
        timing.Enter(RegistrationPhase.Subscribing);
        try
        {
            foreach (var (identifier, exception) in await SetDefinitionAndSubscribeForProjections(acceptedByEngine, reactivateRetired: true))
            {
                failures[identifier] = exception;
            }
        }
        finally
        {
            _registrationSubscribeDeadline = null;
            timing.Skipped = _pendingRevival.Count;
            timing.Mark(RegistrationPhase.Subscribing);
        }

        // Merge fully accepted definitions. Storage upgrades were already retained after SetDefinition:
        // a later namespace failure must not roll them back to legacy defaults. Other failed definitions
        // stay out so the next registration reconciles every layer idempotently.
        MergeIntoState(changedDefinitions.Where(definition => !failures.ContainsKey(definition.Identifier)));
        await WriteStateAsync();
    }

    /// <summary>
    /// Startup and namespace notifications are documented fresh subscriptions: unlike watchdog repair,
    /// they may end quarantine, but never revive a retired observer.
    /// </summary>
    /// <param name="added">The <see cref="NamespaceAdded"/> notification.</param>
    /// <returns>Awaitable task.</returns>
    Task OnNamespaceAdded(NamespaceAdded added) => SubscribeInNamespace(added.Namespace, reconcile: false);

    void LogWhatChanged(List<ProjectionDefinition> changed)
    {
        // A registration that changes a handful of definitions again and again is the thing worth seeing; a
        // deployment that changes most of them is not, and would only fill the log.
        if (changed.Count == 0 || changed.Count > MaxChangedDefinitionsLogged) return;

        logger.ChangedDefinitions(_eventStoreName, string.Join(", ", changed.Select(definition => $"{definition.Identifier} ({_changeReasons.GetValueOrDefault(definition.Identifier, "changed")})")));
    }

    async Task LeadSharedRegistration(string signature, ProjectionRegistrationSubmission submission, RegistrationRoute.Origin route, CancellationToken abandoned)
    {
        try
        {
            // The apply is queued on the grain's ordinary turn. When the callers leave while it waits there, the
            // registration is marked so that its turn is skipped instead of applying work nobody is waiting for.
            await using var abandonment = abandoned.Register(() => _abandonedRegistrations[signature] = 0);
            using var marker = RegistrationRoute.Enter(route, RegistrationKind.Projections);
            await GrainFactory.GetGrain<IProjectionsManager>(_eventStoreName).Register(submission.Definitions, submission.FullSetOwner, submission.Registrant, submission.Version);
        }
        finally
        {
            _abandonedRegistrations.TryRemove(signature, out _);
        }
    }

    async Task<(List<ProjectionDefinition> Changed, List<ProjectionDefinition> VersionOnly)> GetChangedDefinitions(IEnumerable<ProjectionDefinition> definitions)
    {
        // Comparing asks the store about each definition. Doing that one after the other made a registration of a
        // large client cost one round trip per definition before anything else happened; the answers are
        // independent, so a bounded number are asked at once and the submitted order is kept.
        var submitted = definitions.ToArray();
        var reasons = new string?[submitted.Length];
        using var gate = new SemaphoreSlim(ChangeDetectionConcurrency);
        await Task.WhenAll(submitted.Select(async (definition, index) =>
        {
            await gate.WaitAsync();
            try
            {
                reasons[index] = await ChangeReason(definition);
            }
            finally
            {
                gate.Release();
            }
        }));

        var changed = new List<ProjectionDefinition>();
        var versionOnly = new List<ProjectionDefinition>();
        _changeReasons = [];
        for (var index = 0; index < submitted.Length; index++)
        {
            if (reasons[index] is null) continue;

            // Only the version differs: that is recorded, not registered.
            if (reasons[index]!.StartsWith(VersionChangeReasonPrefix, StringComparison.Ordinal))
            {
                versionOnly.Add(submitted[index]);
                continue;
            }

            changed.Add(submitted[index]);
            _changeReasons[submitted[index].Identifier] = reasons[index]!;
        }

        return (changed, versionOnly);
    }

    /// <summary>
    /// Says why a submitted definition needs work, or nothing when it does not.
    /// </summary>
    /// <param name="definition">The submitted definition.</param>
    /// <returns>The reason, or null when the definition is unchanged.</returns>
    async Task<string?> ChangeReason(ProjectionDefinition definition)
    {
        var existing = State.Projections.FirstOrDefault(p => p.Identifier == definition.Identifier);
        if (existing is null)
        {
            return "not registered";
        }

        var compareResult = await projectionDefinitionComparer.Compare(
            new ProjectionKey(definition.Identifier, _eventStoreName),
            existing,
            definition);

        // Metadata and a legacy storage refresh must reach the engine and storage without evolution.
        // A registration without a version never counts as a version change.
        if (existing.HasLegacyStorageFields && !definition.HasLegacyStorageFields) return "legacy storage";
        if (compareResult != ProjectionDefinitionCompareResult.Same) return $"definition {compareResult}";
        if (!(existing.Tags ?? []).SequenceEqual(definition.Tags ?? [])) return "tags";
        if (!string.IsNullOrWhiteSpace(definition.Version) && existing.Version != definition.Version) return $"{VersionChangeReasonPrefix}{existing.Version ?? "none"} to {definition.Version}";
        return null;
    }

    async Task<IEnumerable<ProjectionDefinition>> GetRetiredDefinitions(ProjectionDefinition[] definitions)
    {
        if (definitions.Length == 0) return [];

        // Only query the submitted unchanged projections, and only return their retired identifiers. Loading
        // every observer's full state makes identical client registrations pay for unrelated observers and failures.
        // The observer's subscription call still makes the authoritative retirement decision inside its own turn.
        var observerIds = definitions.Select(definition => (ObserverId)definition.Identifier).Distinct().ToArray();
        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        var retired = new HashSet<ObserverId>();
        foreach (var namespaceName in namespaces)
        {
            retired.UnionWith(await storage.GetEventStore(_eventStoreName).GetNamespace(namespaceName).Observers.GetRetired(observerIds));
        }

        return definitions.Where(definition => retired.Contains(definition.Identifier));
    }

    async Task SetDefinitionAndSubscribeForAllProjections()
    {
        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        await Task.WhenAll(namespaces.Select(namespaceName => SubscribeInNamespace(namespaceName, reconcile: false)));
    }

    async Task<IReadOnlyDictionary<ProjectionId, Exception>> SetDefinitionAndSubscribeForProjections(IEnumerable<ProjectionDefinition> definitions, bool reactivateRetired)
    {
        var namespaces = await GrainFactory.GetGrain<INamespaces>(_eventStoreName).GetAll();
        var readModelDefinitions = (await GrainFactory.GetGrain<IReadModelsManager>(_eventStoreName).GetDefinitions())
            .ToDictionary(readModel => readModel.Identifier);

        // Failures are isolated per definition: one projection that cannot set its definition or subscribe must not
        // keep the others from landing, and the caller decides whether the collected failures surface as an error
        // (registration) or are only logged (the timer-driven resubscription pass).
        var failures = new ConcurrentDictionary<ProjectionId, Exception>();
        await Task.WhenAll(definitions.Select(async definition =>
        {
            try
            {
                // Timer passes can yield while a registration replaces the captured definitions.
                // Registrations themselves must use their incoming definition, not the old stored one.
                if (!reactivateRetired)
                {
                    var current = State.Projections.FirstOrDefault(projection => projection.Identifier == definition.Identifier);
                    if (current is null || IsBeingReplaced(current)) return;
                    definition = current;
                }

                if (!readModelDefinitions.TryGetValue(definition.ReadModel, out var readModelDefinition))
                {
                    logger.MissingReadModelDefinitionForProjection(definition.Identifier, definition.ReadModel);
                    failures[definition.Identifier] = new ReadModelNotFound(definition.ReadModel);
                    return;
                }

                await SetDefinitionAndSubscribeForProjection(namespaces, definition, readModelDefinition, reactivateRetired);
            }
            catch (Exception exception)
            {
                failures[definition.Identifier] = exception;
                logger.FailedSettingDefinitionAndSubscribing(exception, definition.Identifier);
            }
        }));

        return failures;
    }

    async Task<IReadOnlyList<ProjectionDefinition>> RegisterWithEngine(IReadOnlyList<ProjectionDefinition> definitions, Dictionary<ProjectionId, Exception> failures)
    {
        var result = await projectionsService.Register(_eventStoreName, definitions);
        if (!result.TryGetError(out var error))
        {
            return definitions;
        }

        foreach (var (identifier, failure) in error.Failures)
        {
            failures[identifier] = failure;
            logger.FailedRegisteringProjectionWithEngine(failure, identifier);
        }

        return definitions.Where(definition => !error.Failures.ContainsKey(definition.Identifier)).ToList();
    }

    void MergeIntoState(IEnumerable<ProjectionDefinition> definitions)
    {
        var projections = State.Projections.ToList();
        foreach (var definition in definitions)
        {
            var existingIndex = projections.FindIndex(p => p.Identifier == definition.Identifier);
            if (existingIndex >= 0)
            {
                projections[existingIndex] = definition;
            }
            else
            {
                projections.Add(definition);
            }
        }

        _lastRegistrationSignature = null;
        State.Projections = projections;
    }

    async Task SetDefinitionAndSubscribeForProjection(IEnumerable<EventStoreNamespaceName> namespaces, ProjectionDefinition definition, ReadModelDefinition readModelDefinition, bool reactivateRetired)
    {
        ForgetSubscriptionsFor(definition.Identifier);
        logger.SettingDefinition(definition.Identifier);
        await SetProjectionDefinition(definition);

        // SetDefinition has committed the storage upgrade even if a namespace subscription fails next.
        // Keep timer retries from forwarding the old, lossy snapshot back to the authoritative grain.
        if (!definition.HasLegacyStorageFields && State.Projections.Any(existing => existing.Identifier == definition.Identifier && existing.HasLegacyStorageFields))
        {
            MergeIntoState([definition]);
        }

        if (!definition.IsActive)
        {
            return;
        }

        await Task.WhenAll(namespaces.Select(namespaceName => SubscribeIfNotSubscribed(definition, readModelDefinition, namespaceName, reactivateRetired, boundedByRegistration: reactivateRetired)));
    }

    async Task<bool> IsReplayable(ReadModelDefinition readModelDefinition)
    {
        if (readModelDefinition.Sink.ExternalService is not { } configuration) return true;
        if (configuration.Replay != Concepts.Sinks.ExternalServiceReplay.Derived) return configuration.IsReplayable;
        return configuration.IsReplayableAgainst(await storage.GetEventStore(_eventStoreName).ExternalServices.GetAll());
    }

    async Task SubscribeIfNotSubscribed(ProjectionDefinition definition, ReadModelDefinition readModelDefinition, EventStoreNamespaceName namespaceName, bool reactivateRetired, bool reconcile = false, bool boundedByRegistration = false)
    {
        if (!definition.IsActive || definition.UsesUnsupportedEventSequence())
        {
            return;
        }

        var observer = GrainFactory.GetGrain<IObserver>(new ObserverKey(definition.Identifier, _eventStoreName, namespaceName, definition.EventSequenceId));
        var pair = (definition.Identifier, namespaceName);

        // State stored in an external service that cannot be replayed makes the observer that writes it non-replayable.
        var isReplayable = await IsReplayable(readModelDefinition);

        // Always call Subscribe even when the observer thinks it is already
        // subscribed. For [KeepAlive] grains that survive deactivation
        // collection, the in-memory subscription state can be stale after
        // databases are dropped. Subscribe is idempotent and re-reads
        // persistent state, which detects the reset.
        Task SubscribeAs<TSubscriber>(Engine.IProjection projection)
            where TSubscriber : IObserverSubscriber
        {
            if (reconcile)
            {
                return observer.ReconcileSubscription<TSubscriber>(ObserverType.Projection, EventTypeSet.From(projection.EventTypes), localSiloDetails.SiloAddress, definition.SubscribesToAllEvents, definition.GenerationDelivery, isReplayable: isReplayable);
            }

            if (definition.SubscribesToAllEvents)
            {
                return observer.SubscribeToAllEvents<TSubscriber>(ObserverType.Projection, localSiloDetails.SiloAddress, isReplayable: isReplayable, reactivateRetired: reactivateRetired);
            }

            if (definition.GenerationDelivery == EventGenerationDelivery.Pinned)
            {
                return observer.SubscribeWithGenerationDelivery<TSubscriber>(ObserverType.Projection, EventTypeSet.From(projection.EventTypes), localSiloDetails.SiloAddress, definition.GenerationDelivery, isReplayable: isReplayable, reactivateRetired: reactivateRetired);
            }

            return observer.Subscribe<TSubscriber>(ObserverType.Projection, EventTypeSet.From(projection.EventTypes), localSiloDetails.SiloAddress, isReplayable: isReplayable, reactivateRetired: reactivateRetired);
        }

        // The throttle is taken before the projection is built: building one per definition x namespace pair ahead of
        // the gate ran thousands of them at once on a large registration, CPU the subscribes then had to compete for.
        if (reactivateRetired) _pendingRevival.TryAdd(pair, default);
        _subscribed.TryRemove(pair, out _);
        var deadline = GetSubscriptionAdmissionDeadline(boundedByRegistration);
        var acquired = false;
        try
        {
            acquired = await WaitForSubscriptionAdmission(deadline);
            if (!acquired) return;
            if (MustDeferSubscription(definition, deadline, reactivateRetired)) return;

            logger.Subscribing(definition.Identifier, namespaceName);
            var projection = await projectionFactory.Create(_eventStoreName, namespaceName, definition, readModelDefinition);

            logger.SubscribingWithEventTypes(
                definition.Identifier,
                projection.EventTypes.Count(),
                string.Join(", ", projection.EventTypes.Select(et => et.Id)));

            if (reconcile)
            {
                var state = await observer.GetState();
                if (state.AlertDisposition == AlertDisposition.Retired || state.RunningState == ObserverRunningState.Quarantined) return;
            }

            // Subscribing interleaves with registration and retirement, and waiting for admission and building the
            // projection can outlast both. A definition replaced meanwhile must not subscribe: its event types would
            // replace those of the one that replaced it. What is owed stays owed, for the current definition to settle.
            if (!IsTheDefinitionToSubscribe(definition)) return;

            // The subscriber type is how the observer learns whether the projection's partitions may be spread across
            // the silos of a cluster. A projection that can collapse several event sources onto one read model
            // document is serialized by a process-local lock, so all of its partitions must reach one activation.
            await (projection.IsEventSourceKeyed
                ? SubscribeAs<IProjectionObserverSubscriber>(projection)
                : SubscribeAs<ICollapsingProjectionObserverSubscriber>(projection));

            // Only on success - a pair left out here is one the next registration reconciles. Concurrent
            // because the fan-out subscribes definitions and namespaces in parallel.
            // Every question is asked before the definition is checked a last time: it can be replaced while any of them
            // is awaited, and nothing may be awaited between that check and what is recorded from it.
            var established = await observer.IsSubscriptionEstablished();
            var settled = established && await HasTheEventTypesOwed(observer, definition, projection, owed: reactivateRetired || _owedResubscribe.ContainsKey(pair));
            if (!IsTheDefinitionToSubscribe(definition))
            {
                // Replaced while the observer was subscribing, which can leave it with the event types of this
                // definition whatever the one that replaced it did. Only that one settles the pair, afresh.
                _subscribed.TryRemove(pair, out _);
                if (established) _owedResubscribe.TryAdd(pair, default);
                ScheduleResubscribeProjectionsThatAreNotSubscribed();
            }
            else if (settled)
            {
                _subscribed.TryAdd(pair, default);
                _pendingRevival.TryRemove(pair, out _);
                _owedResubscribe.TryRemove(pair, out _);
            }
            else
            {
                _subscribed.TryRemove(pair, out _);
            }
        }
        finally
        {
            if (acquired) subscriptionThrottle.Release();
        }
    }

    bool MustDeferSubscription(ProjectionDefinition definition, DateTimeOffset? deadline, bool reactivateRetired) =>
        SubscriptionAdmissionExpired(deadline) || (!reactivateRetired && !IsCurrentActiveDefinition(definition));

    DateTimeOffset? GetSubscriptionAdmissionDeadline(bool boundedByRegistration) => boundedByRegistration
        ? _registrationSubscribeDeadline ?? throw new InvalidOperationException("Registration subscription admission requires a deadline.")
        : null;

    bool SubscriptionAdmissionExpired(DateTimeOffset? deadline) =>
        _subscriptionCancellation.IsCancellationRequested || (deadline.HasValue && _clock.GetUtcNow() >= deadline.Value);

    async Task<bool> WaitForSubscriptionAdmission(DateTimeOffset? deadline)
    {
        var remaining = deadline is { } expires ? expires - _clock.GetUtcNow() : Timeout.InfiniteTimeSpan;
        if (_subscriptionCancellation.IsCancellationRequested) return false;
        if (deadline.HasValue && remaining <= TimeSpan.Zero) return false;

        try
        {
            return await subscriptionThrottle.WaitAsync(remaining, _subscriptionCancellation.Token);
        }
        catch (OperationCanceledException) when (_subscriptionCancellation.IsCancellationRequested)
        {
            return false;
        }
    }

    Task OnError(Exception exception) => Task.CompletedTask;

    void ScheduleResubscribeProjectionsThatAreNotSubscribed()
    {
        // Mark pending namespace passes immediately, before a timer can join their stale snapshots.
        // Sets and flags coalesce requests; completion drains at most one pending rerun at a time.
        _namespaceReruns.UnionWith(_namespaceSubscriptions.Keys);
        if (_resubscribeRunning)
        {
            _resubscribeRequested = true;
            return;
        }

        _resubscribeTimer?.Dispose();
        _resubscribeTimer = this.RegisterGrainTimer(
            async _ =>
            {
                _resubscribeTimer?.Dispose();
                _resubscribeTimer = null;

                // Failures are logged by the fan-out itself. Nothing can surface them to the registration that
                // scheduled this - it has already returned - and a dark projection from an earlier activation is
                // not that registration's failure to report.
                await ResubscribeProjectionsThatAreNotSubscribed();
            },

            // Interleaved for the same reason the activation-time pass is: this grain is non-reentrant, so a timer
            // running like a grain call would hold the activation's turn for the whole throttled fan-out and every
            // queued Register would time out behind it. Nothing here needs the turn - the fan-out has its own
            // throttle, the subscribe path is idempotent, and the in-flight guard collapses overlapping passes.
            new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan, Interleave = true });
    }

    void ScheduleSetDefinitionAndSubscribe()
    {
        _subscribeTimer?.Dispose();
        _subscribeTimer = this.RegisterGrainTimer(
            async _ =>
            {
                _subscribeTimer?.Dispose();
                _subscribeTimer = null;
                await SetDefinitionAndSubscribeForAllProjections();
            },

            // Interleaved on purpose. A grain timer defaults to running like a grain call, which on a
            // non-reentrant grain means holding the activation's turn for the callback's whole duration -
            // and this callback subscribes every projection to every namespace, throttled, with each
            // subscribe also recovering that observer's failed partitions. On a large artifact set that
            // outlasts a caller's response timeout, so every client's Register queued behind it timed out
            // while the work it was waiting for was already being done. Nothing here needs the turn: the
            // fan-out has its own throttle and the subscribe path is idempotent.
            new GrainTimerCreationOptions { DueTime = TimeSpan.Zero, Period = Timeout.InfiniteTimeSpan, Interleave = true });
    }
}
