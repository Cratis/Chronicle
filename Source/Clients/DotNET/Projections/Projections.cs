// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Reactive.Linq;
using System.Reflection;
using System.Text.Json;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Transactions;
using Cratis.Monads;
using Cratis.Serialization;
using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IProjections"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="Projections"/> class.
/// </remarks>
/// <param name="eventStore"><see cref="IEventStore"/> the projections belongs to.</param>
/// <param name="eventTypes">All the <see cref="IEventTypes"/>.</param>
/// <param name="clientArtifacts">Optional <see cref="IClientArtifactsProvider"/> for the client artifacts.</param>
/// <param name="namingPolicy">The <see cref="INamingPolicy"/> to use for converting names during serialization.</param>
/// <param name="artifactsActivator"><see cref="IClientArtifactsActivator"/> for activating instances of projections.</param>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> to use for any JSON serialization.</param>
/// <param name="logger"><see cref="ILogger{Projections}"/> for logging.</param>
public class Projections(
    IEventStore eventStore,
    IEventTypes eventTypes,
    IClientArtifactsProvider clientArtifacts,
    INamingPolicy namingPolicy,
    IClientArtifactsActivator artifactsActivator,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<Projections> logger) : IProjections, IKnowPassiveProjections, IKnowProjectionEventSequences, IKnowReadModelContainerNames
{
    /// <summary>
    /// How long registration waits for the kernel to apply what it accepted before it carries on.
    /// </summary>
    static readonly TimeSpan _maxWaitForAcceptedRegistration = TimeSpan.FromMinutes(5);

    readonly IChronicleServicesAccessor _servicesAccessor = (eventStore.Connection as IChronicleServicesAccessor)!;
    readonly Lock _explicitLock = new();
    readonly Dictionary<Type, IExplicitProjection> _explicitProjections = [];
    readonly HashSet<Type> _registeredAtRuntime = [];
    readonly HashSet<Type> _warnedAboutRootRemovalViaJoin = [];
    Dictionary<Type, IProjectionHandler> _handlersByType = new();
    Dictionary<Type, IProjectionHandler> _handlersByModelType = new();
    Dictionary<Type, IProjectionHandler> _modelBoundHandlers = new();
    Dictionary<Type, ProjectionDefinition> _definitionsByType = new();
    Dictionary<Type, IProjectionHandler> _discoveredHandlersByModelType = new();
    Dictionary<Type, ExplicitProjectionRegistration> _explicitRegistrations = new();
    Dictionary<Type, string> _discoveredContainerNames = new();
    Dictionary<Type, string> _containerNames = new();
    Dictionary<Type, Exception> _explicitFailures = new();
    IImmutableList<ProjectionDefinition> _discoveredDefinitions = ImmutableList<ProjectionDefinition>.Empty;
    IImmutableList<ArtifactRegistration> _discoveredArtifactRegistrations = ImmutableList<ArtifactRegistration>.Empty;
    IEnumerable<IProjectionHandler> _explicitHandlers = [];
    bool _discovered;

    /// <summary>Raised after definitions are registered successfully.</summary>
    internal event Action? Registered;

    /// <summary>
    /// Gets or sets the callback that ensures a subscription to the source event store of a runtime-registered inbox projection.
    /// </summary>
    /// <remarks>The arguments are the source event store and the identifier of the projection that needs it.</remarks>
    internal Func<string, string, Task>? ExternalEventStoreSubscriptionRequired { get; set; }

    /// <summary>
    /// Gets or sets the callback that withdraws what <see cref="ExternalEventStoreSubscriptionRequired"/> contributed when the projection could not be registered.
    /// </summary>
    /// <remarks>The arguments are the source event store and the identifier of the projection.</remarks>
    internal Func<string, string, Task>? ExternalEventStoreSubscriptionWithdrawn { get; set; }

    /// <summary>
    /// Gets the fallback monitor used by native registries on custom stores.
    /// </summary>
    internal object ReadModelOwnershipSync { get; } = new();

    /// <summary>
    /// Gets the generation delivery policy supplied by the event store.
    /// </summary>
    internal Observation.EventGenerationDelivery GenerationDelivery { get; init; }

    /// <summary>
    /// Gets or sets where model-bound projection definitions come from. The default discovers them; a source must hand back
    /// definitions this instance owns, because generation delivery is applied to them afterwards.
    /// </summary>
    internal IModelBoundProjectionsSource ModelBoundSource { get; set; } = ModelBoundProjectionsSource.Default;

    /// <summary>
    /// Gets or sets the optional shared fluent projection type metadata.
    /// </summary>
    internal IReadOnlyList<FluentProjectionArtifact>? FluentArtifacts { get; set; }

    /// <summary>
    /// Gets the software version of the application, sent with every registration so the kernel can ignore one that
    /// is older than what it has stored. Left unset, registrations carry no version and are never ignored.
    /// </summary>
    internal string? SoftwareVersion { get; init; }

    /// <summary>
    /// Gets the discovery of graph projections, which target a property graph instead of a document read model.
    /// </summary>
    internal Graphs.GraphProjections? Graphs { get; init; }

    /// <summary>
    /// Gets the identifier of the current connection, sent with every registration so the kernel knows which live
    /// connection declares the projections. It is optional: a registration without it still succeeds.
    /// </summary>
    internal string? CurrentConnectionId => eventStore.Connection?.Lifecycle?.ConnectionId?.ToString();

    /// <summary>
    /// Gets all the <see cref="ProjectionDefinition">projection definitions</see>.
    /// </summary>
    internal IImmutableList<ProjectionDefinition> Definitions { get; private set; } = ImmutableList<ProjectionDefinition>.Empty;

    /// <summary>
    /// Gets the per-artifact outcome of the last <see cref="Discover"/>, covering every declared projection artifact -
    /// the fluent <see cref="IProjectionFor{TReadModel}"/> implementations and the model-bound read models.
    /// </summary>
    /// <remarks>
    /// An artifact with no failure has a definition and travels in the batch <see cref="Register"/> sends. This is a
    /// discovery fact rather than a verdict: it is <see cref="IEventStore.RegisterAll"/> that publishes it as an
    /// outcome, and only once the kernel call carrying these definitions has returned.
    /// </remarks>
    internal IImmutableList<ArtifactRegistration> ArtifactRegistrations { get; private set; } = ImmutableList<ArtifactRegistration>.Empty;

    /// <inheritdoc/>
    public bool HasFor(ProjectionId projectionId) => Definitions.Any(_ => _.Identifier == projectionId);

    /// <inheritdoc/>
    public bool HasFor<TReadModel>() => _handlersByModelType.ContainsKey(typeof(TReadModel));

    /// <inheritdoc/>
    public bool HasFor(Type readModelType) => _handlersByModelType.ContainsKey(readModelType);

    /// <inheritdoc/>
    public IEnumerable<IProjectionHandler> GetAllHandlers() => _handlersByType.Values.Concat(_modelBoundHandlers.Values).Concat(_explicitHandlers);

    /// <inheritdoc/>
    public IProjectionHandler GetHandlerFor<TProjection>()
        where TProjection : IProjection => _handlersByType[typeof(TProjection)];

    /// <inheritdoc/>
    public ProjectionId GetProjectionIdFor<TProjection>()
        where TProjection : IProjection => _handlersByType[typeof(TProjection)].Id;

    /// <inheritdoc/>
    public ProjectionId GetProjectionIdForModel<TReadModel>() => GetProjectionIdForModel(typeof(TReadModel));

    /// <inheritdoc/>
    public ProjectionId GetProjectionIdForModel(Type readModelType) => _handlersByModelType[readModelType].Id;

    /// <inheritdoc/>
    public Task<IEnumerable<Observation.FailedPartition>> GetFailedPartitionsFor<TProjection>()
        where TProjection : IProjection =>
            GetFailedPartitionsFor(typeof(TProjection));

    /// <inheritdoc/>
    public Task<IEnumerable<Observation.FailedPartition>> GetFailedPartitionsFor(Type projectionType)
    {
        var handler = GetHandlerForProjectionOrReadModelType(projectionType);
        return handler.GetFailedPartitions();
    }

    /// <inheritdoc/>
    public Task<ProjectionState> GetStateFor<TProjection>()
        where TProjection : IProjection
    {
        var projectionType = typeof(TProjection);
        var handler = _handlersByType[projectionType];
        return handler.GetState();
    }

    /// <inheritdoc/>
    public Task<ProjectionState> GetStateForModel<TReadModel>() => GetStateForModel(typeof(TReadModel));

    /// <inheritdoc/>
    public Task<ProjectionState> GetStateForModel(Type readModelType) => _handlersByModelType[readModelType].GetState();

    /// <inheritdoc/>
    public Task<IEnumerable<Observation.FailedPartition>> GetFailedPartitionsForModel<TReadModel>() => GetFailedPartitionsForModel(typeof(TReadModel));

    /// <inheritdoc/>
    public Task<IEnumerable<Observation.FailedPartition>> GetFailedPartitionsForModel(Type readModelType) => _handlersByModelType[readModelType].GetFailedPartitions();

    /// <inheritdoc/>
    public Task<JobId> Replay<TProjection>()
        where TProjection : IProjection
    {
        var projectionType = typeof(TProjection);
        var handler = _handlersByType[projectionType];
        return Replay(handler.Id);
    }

    /// <inheritdoc/>
    public async Task<JobId> Replay(ProjectionId projectionId)
    {
        var response = await _servicesAccessor.Services.Observers.Replay(new Contracts.Observation.Replay
        {
            EventStore = eventStore.Name,
            Namespace = eventStore.Namespace,
            ObserverId = projectionId,
            EventSequenceId = string.Empty
        });
        return Guid.TryParse(response.JobId, out var value) ? new JobId(value) : JobId.NotSet;
    }

    /// <inheritdoc/>
    public Task<FastForwardResult> FastForward<TProjection>()
        where TProjection : IProjection => FastForward(_handlersByType[typeof(TProjection)].Id);

    /// <inheritdoc/>
    public Task<FastForwardResult> FastForward(ProjectionId projectionId) =>
        ObserverFastForwarder.FastForward(_servicesAccessor.Services.Observers, eventStore.Name, eventStore.Namespace, projectionId);

    /// <inheritdoc/>
    public IEnumerable<(string EventStoreName, IEnumerable<EventTypeId> EventTypeIds)> GetExternalEventStoreSubscriptions()
    {
        return Definitions
            .Where(d => d.EventSequenceId.StartsWith(EventSequenceId.InboxPrefix, StringComparison.Ordinal))
            .GroupBy(d => d.EventSequenceId[EventSequenceId.InboxPrefix.Length..])
            .Select(g => (
                EventStoreName: g.Key,
                EventTypeIds: g.SelectMany(ProjectionSubscriptionEventTypes.For)
                    .Distinct()
                    .AsEnumerable()))
            .ToList();
    }

    /// <inheritdoc/>
    public Task Discover()
    {
        lock (ReadModelBuilderOwnership.SyncFor(eventStore, ReadModelOwnershipSync))
        {
            var catalog = new Reducers.ReducerCatalog(clientArtifacts, eventTypes, new Reducers.ReducerValidator());
            foreach (var model in clientArtifacts.Projections.Select(ProjectionTypeExtensions.GetReadModelType).Concat(clientArtifacts.ModelBoundProjections))
            {
                ReadModelBuilderOwnership.Validate(eventStore, clientArtifacts, catalog, model, model, false);
            }
            foreach (var model in _explicitProjections.Keys)
            {
                ReadModelBuilderOwnership.Validate(eventStore, clientArtifacts, catalog, model, model, false);
            }

            return DiscoverCore();
        }
    }

    /// <inheritdoc/>
    public Task<IProjectionHandler> Register<TReadModel>(Action<IProjectionBuilderFor<TReadModel>> define, ProjectionId? id = null)
    {
        ArgumentNullException.ThrowIfNull(define);
        return RegisterExplicit<TReadModel>(new DeclarativeExplicitProjection<TReadModel>(define, id ?? ArtifactIdentity.ModelProjectionIdFor(typeof(TReadModel))));
    }

    /// <inheritdoc/>
    public Task<IProjectionHandler> Register<TReadModel>() =>
        RegisterExplicit<TReadModel>(new ModelBoundExplicitProjection(typeof(TReadModel)));

    /// <inheritdoc/>
    public async Task Register() => await RegisterPrepared(PrepareRegistration());

    /// <inheritdoc/>
    public async Task<ProjectionQueryResult> Query(string declaration, string eventSequenceId = "event-log")
    {
        ReadProtectionGuard.Read(nameof(Query));
        var result = await _servicesAccessor.Services.Projections.Preview(new PreviewProjectionRequest
        {
            EventStore = eventStore.Name,
            Namespace = eventStore.Namespace,
            EventSequenceId = eventSequenceId,
            Declaration = declaration
        });

        if (result.Value1 is not null)
        {
            throw new UnableToQueryProjection(result.Value1.Errors.Select(e => e.Message));
        }

        var queryResult = result.Value0!;
        return new ProjectionQueryResult([.. queryResult.ReadModelEntries]);
    }

    /// <inheritdoc/>
    bool IKnowPassiveProjections.IsPassive(Type readModelType) =>
        _handlersByModelType.TryGetValue(readModelType, out var handler) &&
        Definitions.Any(definition => definition.Identifier == handler.Id.Value && !definition.IsActive);

    /// <inheritdoc/>
    EventSequenceId IKnowProjectionEventSequences.GetEventSequenceIdForModel(Type readModelType)
    {
        if (_handlersByModelType.TryGetValue(readModelType, out var handler) &&
            Definitions.FirstOrDefault(candidate => candidate.Identifier == handler.Id.Value) is { } definition)
        {
            return definition.EventSequenceId;
        }

        return EventSequenceId.Log;
    }

    /// <inheritdoc/>
    string? IKnowReadModelContainerNames.GetContainerNameOverride(Type readModelType) =>
        _containerNames.GetValueOrDefault(readModelType);

    /// <summary>
    /// Builds the complete projection registration payload before any effects.
    /// </summary>
    /// <returns>The prepared registration payload.</returns>
    internal RegisterRequest PrepareRegistration() => new()
    {
        EventStore = eventStore.Name,
        Owner = ProjectionOwner.Client,
        Projections = [.. Definitions],

        // The registration only claims to be the client's full set when discovery has run and every discovered
        // artifact produced a definition. An artifact whose definition could not be built is excluded from the
        // batch, and claiming a full set then would make the kernel retire a projection that still exists in
        // the client.
        Registrant = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name ?? string.Empty,
        Version = SoftwareVersion,
        ConnectionId = CurrentConnectionId,
        FullSet = _discovered && ArtifactRegistrations.All(registration => registration.IsRegistered)
    };

    /// <summary>
    /// Sends a prepared projection payload and notifies registration listeners.
    /// </summary>
    /// <param name="request">The prepared payload.</param>
    /// <returns>The registration operation.</returns>
    internal async Task RegisterPrepared(RegisterRequest request)
    {
        await RegisterAndWaitForApplication(request);
        Registered?.Invoke();
    }

    /// <summary>
    /// Add an explicit projection that is built by the next <see cref="Discover"/> rather than immediately.
    /// </summary>
    /// <param name="projection">The <see cref="IExplicitProjection"/> to add.</param>
    /// <remarks>
    /// This is how a registration made while the client is being configured reaches the event store: at that point the
    /// event types the definition refers to are not known yet, so building it is left to discovery, which knows them.
    /// </remarks>
    internal void Add(IExplicitProjection projection)
    {
        lock (_explicitLock)
        {
            _explicitProjections[projection.ReadModelType] = projection;
        }
    }

    /// <summary>
    /// Forget the projections registered explicitly on this event store after it was created, keeping the ones it
    /// received from the client's options.
    /// </summary>
    /// <remarks>
    /// This takes them out of what this client declares, so the next registration of the full set retires them in
    /// Chronicle like any other projection the client stops declaring. It exists for hosts that reuse one event store
    /// across isolated runs, such as a specification fixture resetting between specifications.
    /// </remarks>
    internal void ForgetRuntimeRegistrations()
    {
        lock (_explicitLock)
        {
            foreach (var readModelType in _registeredAtRuntime)
            {
                _explicitProjections.Remove(readModelType);
            }

            _registeredAtRuntime.Clear();
            (_explicitRegistrations, _explicitFailures) = BuildExplicitProjections(_discoveredHandlersByModelType, _discoveredContainerNames);
            Compose();
        }
    }

    /// <summary>
    /// Resolve the <see cref="IProjectionHandler"/> for a type that is either a projection type or a read model type.
    /// </summary>
    /// <param name="type">The projection type or read model type to resolve for.</param>
    /// <returns>The <see cref="IProjectionHandler"/> for the type.</returns>
    /// <remarks>
    /// Fluent projections are addressable by their own type, while model-bound projections have no projection type at
    /// all - their handler is only ever keyed by the read model it projects to. A caller holding either handle has to
    /// land on the same handler, so the projection type is tried first and the read model type second.
    /// </remarks>
    internal IProjectionHandler GetHandlerForProjectionOrReadModelType(Type type) =>
        _handlersByType.TryGetValue(type, out var handler) ? handler : _handlersByModelType[type];

    static IEnumerable<(Type Owner, ProjectionId Id, bool IsFluent)> DiscoveredOwners(
        IDictionary<Type, ProjectionDefinition> definitions,
        IDictionary<Type, IProjectionHandler> modelBoundHandlers) =>
        definitions.Select(pair => (pair.Key, (ProjectionId)pair.Value.Identifier, true))
            .Concat(modelBoundHandlers.Select(pair => (pair.Key, pair.Value.Id, false)));

    static void ValidateProjectionOwners(IEnumerable<(Type Owner, ProjectionId Id, bool IsFluent)> owners)
    {
        foreach (var group in owners.GroupBy(owner => owner.Id))
        {
            var declarations = group.Select(owner => (owner.Owner, owner.IsFluent)).Distinct().ToArray();
            if (declarations.Length > 1)
            {
                throw new MultipleProjectionsWithSameIdFound(group.Key, declarations.Select(declaration => declaration.Owner));
            }
        }
    }

    static string? InboxSourceOf(string sequenceId) =>
        sequenceId.StartsWith(EventSequenceId.InboxPrefix, StringComparison.Ordinal) ? sequenceId[EventSequenceId.InboxPrefix.Length..] : null;

    Task DiscoverCore()
    {
        var (modelBoundDefinitions, modelBoundFailures) = ModelBoundSource.Discover(clientArtifacts, namingPolicy, eventTypes, logger, eventStore.Name?.Value);
        ApplyGenerationDelivery(modelBoundDefinitions, modelBoundFailures);
        var fluentArtifacts = FluentArtifacts ?? clientArtifacts.Projections.Select(FluentProjectionArtifact.Discover);
        var (definitionsByType, failures, containerNames) = FindAllProjectionDefinitions(eventTypes, fluentArtifacts, artifactsActivator, jsonSerializerOptions);

        foreach (var (projectionType, definition) in definitionsByType)
        {
            WarnAboutRootRemovalViaJoin(projectionType.GetReadModelType(), definition);
        }

        foreach (var (readModelType, definition) in modelBoundDefinitions)
        {
            WarnAboutRootRemovalViaJoin(readModelType, definition);
        }

        var handlersByType = definitionsByType.ToDictionary(
                kvp => kvp.Key,
                kvp => CreateHandler(kvp.Value, kvp.Key.GetReadModelType(), containerNames.GetValueOrDefault(kvp.Key.GetReadModelType())) as IProjectionHandler);

        var modelBoundHandlers = modelBoundDefinitions.ToDictionary(
            kvp => kvp.Key,
            kvp => CreateHandler(kvp.Value, kvp.Key, containerNames.GetValueOrDefault(kvp.Key)) as IProjectionHandler);

        // The read model index holds one handler per read model, and asking for a projection by the model it maintains
        // is the only handle a model-bound projection has. So a read model claimed twice leaves the second projection
        // addressable only if it has a type of its own - and a model-bound one does not. Both are still registered and
        // both still write to the read model, which is the part worth knowing about; say so rather than resolving it
        // silently by declaration order.
        var discoveredHandlersByModelType = ClaimReadModels(handlersByType, modelBoundHandlers);

        lock (_explicitLock)
        {
            var (registrations, explicitFailures) = BuildExplicitProjections(discoveredHandlersByModelType, containerNames);
            ValidateProjectionOwners(DiscoveredOwners(definitionsByType, modelBoundHandlers).Concat(ExplicitOwners(registrations, discoveredHandlersByModelType)));
            _definitionsByType = definitionsByType;
            _handlersByType = handlersByType;
            _modelBoundHandlers = modelBoundHandlers;
            _discoveredHandlersByModelType = discoveredHandlersByModelType;
            _discoveredContainerNames = containerNames;

            Graphs?.Discover();

            _discoveredDefinitions =
                ((IEnumerable<ProjectionDefinition>)[
                    .. _definitionsByType.Values.Select(_ => _).ToList(),
                    .. modelBoundDefinitions.Values,
                    .. Graphs?.Registrations.Select(_ => _.Projection) ?? []
                ]).ToImmutableList();

            _discoveredArtifactRegistrations =
                ((IEnumerable<ArtifactRegistration>)[
                    .. _definitionsByType.Keys.Select(type => new ArtifactRegistration(type, null)),
                    .. modelBoundDefinitions.Keys.Select(type => new ArtifactRegistration(type, null)),
                    .. failures.Select(kvp => new ArtifactRegistration(kvp.Key, kvp.Value)),
                    .. modelBoundFailures.Select(kvp => new ArtifactRegistration(kvp.Key, kvp.Value)),
                    .. Graphs?.Failures.Select(kvp => new ArtifactRegistration(kvp.Key, kvp.Value)) ?? []
                ]).ToImmutableList();

            _explicitRegistrations = registrations;
            _explicitFailures = explicitFailures;
            Compose();
        }

        _discovered = true;
        return Task.CompletedTask;
    }

    Dictionary<Type, IProjectionHandler> ClaimReadModels(
        Dictionary<Type, IProjectionHandler> handlersByType,
        Dictionary<Type, IProjectionHandler> modelBoundHandlers)
    {
        var claimedBy = new Dictionary<Type, string>();
        var discoveredHandlersByModelType = ClaimDiscoveredReadModels(handlersByType, claimedBy);
        ClaimModelBoundReadModels(modelBoundHandlers, discoveredHandlersByModelType, claimedBy);
        return discoveredHandlersByModelType;
    }

    Dictionary<Type, IProjectionHandler> ClaimDiscoveredReadModels(Dictionary<Type, IProjectionHandler> handlersByType, Dictionary<Type, string> claimedBy)
    {
        var discoveredHandlersByModelType = new Dictionary<Type, IProjectionHandler>();
        foreach (var kvp in handlersByType)
        {
            var readModelType = kvp.Key.GetReadModelType();
            if (discoveredHandlersByModelType.TryAdd(readModelType, kvp.Value))
            {
                claimedBy[readModelType] = kvp.Key.FullName ?? kvp.Key.Name;
            }
            else
            {
                logger.MoreThanOneProjectionForReadModel(readModelType, kvp.Key.FullName ?? kvp.Key.Name, claimedBy[readModelType]);
            }
        }

        return discoveredHandlersByModelType;
    }

    void ClaimModelBoundReadModels(Dictionary<Type, IProjectionHandler> modelBoundHandlers, Dictionary<Type, IProjectionHandler> discoveredHandlersByModelType, Dictionary<Type, string> claimedBy)
    {
        foreach (var kvp in modelBoundHandlers)
        {
            if (!discoveredHandlersByModelType.TryAdd(kvp.Key, kvp.Value))
            {
                logger.MoreThanOneProjectionForReadModel(kvp.Key, $"the model-bound projection on {kvp.Key.Name}", claimedBy[kvp.Key]);
            }
        }
    }

    async Task RegisterAndWaitForApplication(RegisterRequest request)
    {
        var projections = _servicesAccessor.Services.Projections;
        var tracker = (eventStore as EventStore)?.StartupTracker;
        var epoch = tracker?.ProjectionEpoch;
        await EventStoreStartupTracker.ObserveProjectionSubmission(tracker, () => projections.Register(request));
        await WaitForAcceptedRegistration(request.Registrant, tracker, epoch);
    }

    /// <summary>
    /// Waits until the kernel has applied what it accepted from this registrant.
    /// </summary>
    /// <param name="registrant">The registrant the registration was made as.</param>
    /// <param name="tracker">Startup tracker, when the client owns the store.</param>
    /// <param name="epoch">Connection epoch of the original submission.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="ProjectionRegistrationNotApplied">The kernel accepted the registration but could not apply it.</exception>
    /// <remarks>
    /// The kernel accepts a registration and answers at once; applying it happens in the background. Waiting here with
    /// short calls, instead of one long call, is what keeps a busy kernel from timing the client out: the wait is
    /// bounded and, when it ends, the registration is still the kernel's to apply. A kernel that does not accept
    /// registrations answers after applying them, and has no status to wait for.
    /// </remarks>
    async Task WaitForAcceptedRegistration(string registrant, EventStoreStartupTracker? tracker, long? epoch)
    {
        if (string.IsNullOrEmpty(registrant))
        {
            return;
        }

        var delay = TimeSpan.FromMilliseconds(50);
        var started = TimeProvider.System.GetTimestamp();
        while (true)
        {
            RegistrationStatus status;
            try
            {
                var projections = _servicesAccessor.Services.Projections;
                var request = new GetRegistrationStatusRequest { EventStore = eventStore.Name, Registrant = registrant };
                status = await EventStoreStartupTracker.ObserveProjectionReply(
                    tracker,
                    () => projections.GetRegistrationStatus(request),
                    result => result.State == RegistrationState.Applied,
                    epoch);
            }
            catch (RpcException exception) when (exception.StatusCode == StatusCode.Unimplemented)
            {
                return;
            }

            if (status is null)
            {
                return;
            }

            switch (status.State)
            {
                case RegistrationState.Applied:
                    return;
                case RegistrationState.Failed:
                    throw new ProjectionRegistrationNotApplied(registrant, status.Failure ?? string.Empty);
            }

            if (TimeProvider.System.GetElapsedTime(started) > _maxWaitForAcceptedRegistration)
            {
                logger.RegistrationStillBeingApplied(registrant, _maxWaitForAcceptedRegistration);
                return;
            }

            await Task.Delay(delay);
            delay = TimeSpan.FromMilliseconds(Math.Min(delay.TotalMilliseconds * 2, 2000));
        }
    }

    async Task<IProjectionHandler> RegisterExplicit<TReadModel>(IExplicitProjection projection)
    {
        ExplicitProjectionRegistration registration;
        lock (ReadModelBuilderOwnership.SyncFor(eventStore, ReadModelOwnershipSync))
        {
            lock (_explicitLock)
            {
                var readModelType = projection.ReadModelType;
                ReadModelBuilderOwnership.Validate(eventStore, clientArtifacts, new Reducers.ReducerCatalog(clientArtifacts, eventTypes, new Reducers.ReducerValidator()), readModelType, readModelType, false);
                if (_discoveredHandlersByModelType.TryGetValue(readModelType, out var discovered))
                {
                    // Asking for a discovered model-bound read model to be registered is asking for what is already there.
                    if (projection.IsModelBound && discovered.Id == projection.Id)
                    {
                        ValidateProjectionOwners(CurrentOwners().Append((readModelType, projection.Id, false)));
                        return discovered;
                    }

                    throw new ReadModelAlreadyHasProjection(readModelType, discovered.Id, projection.Id);
                }

                if (_explicitRegistrations.TryGetValue(readModelType, out var existing) && existing.Handler.Id != projection.Id)
                {
                    throw new ReadModelAlreadyHasProjection(readModelType, existing.Handler.Id, projection.Id);
                }

                // Built here rather than deferred so that a mistake in the definition reaches the caller who made it.
                registration = Build(projection, _discoveredContainerNames);
                ValidateProspectiveOwner(readModelType, registration);
                _explicitProjections[readModelType] = projection;
                _registeredAtRuntime.Add(readModelType);
                _explicitRegistrations = new(_explicitRegistrations) { [readModelType] = registration };
                _explicitFailures = _explicitFailures.Where(_ => _.Key != readModelType).ToDictionary(_ => _.Key, _ => _.Value);
                Compose();
            }
        }

        // Before the connection is up there is nothing to send to - the registration pass that runs once it is up
        // includes this projection, because it is now part of the definitions that pass sends.
        if (eventStore.Connection.Lifecycle.IsConnected)
        {
            // Read models are registered before the projections that maintain them, as the full registration pass does.
            await eventStore.ReadModels.Register<TReadModel>();
            var registrant = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name ?? string.Empty;
            var projectionId = registration.Handler.Id.ToString();

            // The subscription is contributed first so a projection that cannot be registered withdraws only its own contribution.
            await EnsureInboxSubscription(registration.Definition.EventSequenceId, projectionId);
            var request = new RegisterRequest
            {
                EventStore = eventStore.Name,
                Owner = ProjectionOwner.Client,
                Projections = [registration.Definition],
                Registrant = registrant,
                Version = SoftwareVersion,
                ConnectionId = CurrentConnectionId,
                FullSet = false
            };
            await RegisterWithSubscriptionRollback(request, registration.Definition.EventSequenceId, projectionId);

            Registered?.Invoke();
        }

        return registration.Handler;
    }

    Task EnsureInboxSubscription(string sequenceId, string projectionId) =>
        ExternalEventStoreSubscriptionRequired is { } ensureSubscription && InboxSourceOf(sequenceId) is { } source
            ? ensureSubscription(source, projectionId)
            : Task.CompletedTask;

    async Task RegisterWithSubscriptionRollback(RegisterRequest request, string sequenceId, string projectionId)
    {
        try
        {
            await RegisterAndWaitForApplication(request);
        }
        catch (Exception registrationFailure)
        {
            try
            {
                await WithdrawInboxSubscription(sequenceId, projectionId);
            }
            catch (Exception withdrawalFailure)
            {
                throw new AggregateException("Projection registration failed and its subscription contribution could not be withdrawn.", registrationFailure, withdrawalFailure);
            }

            throw;
        }
    }

    Task WithdrawInboxSubscription(string sequenceId, string projectionId) =>
        ExternalEventStoreSubscriptionWithdrawn is { } withdraw && InboxSourceOf(sequenceId) is { } source
            ? withdraw(source, projectionId)
            : Task.CompletedTask;

    IEnumerable<(Type Owner, ProjectionId Id, bool IsFluent)> ExplicitOwners(
        IDictionary<Type, ExplicitProjectionRegistration> registrations,
        Dictionary<Type, IProjectionHandler> discoveredHandlers) =>
        registrations.Select(pair => (pair.Key, pair.Value.Handler.Id, false))

            // A matching discovered model-bound declaration is an overlay, not a second owner. A fluent
            // projection on that same read model, however, still owns its own projection identifier.
            .Concat(_explicitProjections.Where(pair => discoveredHandlers.TryGetValue(pair.Key, out var handler) && handler.Id == pair.Value.Id)
                .Select(pair => (pair.Key, pair.Value.Id, false)));

    IEnumerable<(Type Owner, ProjectionId Id, bool IsFluent)> CurrentOwners()
    {
        // Pending options recipes also own identifiers, but preflight must not publish their builds.
        var (registrations, _) = BuildExplicitProjections(_discoveredHandlersByModelType, _discoveredContainerNames, onlyPending: true);
        return DiscoveredOwners(_definitionsByType, _modelBoundHandlers)
            .Concat(ExplicitOwners(registrations, _discoveredHandlersByModelType));
    }

    void ValidateProspectiveOwner(Type readModelType, ExplicitProjectionRegistration registration) =>
        ValidateProjectionOwners(CurrentOwners().Where(owner => owner.IsFluent || owner.Owner != readModelType).Append((readModelType, registration.Handler.Id, false)));

    /// <summary>
    /// Build explicit projections, recording the ones that cannot be built rather than failing discovery.
    /// </summary>
    /// <param name="discoveredHandlers">The discovered projection handlers by read model type.</param>
    /// <param name="discoveredContainerNames">The discovered container name overrides by read model type.</param>
    /// <param name="onlyPending">Whether to stage only pending recipes, retaining already built registrations and failures.</param>
    /// <remarks>
    /// Must be called while holding the explicit lock. An explicit projection maintaining a read model that discovery
    /// found is dropped when it is the very same model-bound projection, and reported as a failure otherwise.
    /// </remarks>
    (Dictionary<Type, ExplicitProjectionRegistration> Registrations, Dictionary<Type, Exception> Failures) BuildExplicitProjections(Dictionary<Type, IProjectionHandler> discoveredHandlers, IReadOnlyDictionary<Type, string> discoveredContainerNames, bool onlyPending = false)
    {
        var registrations = onlyPending ? new Dictionary<Type, ExplicitProjectionRegistration>(_explicitRegistrations) : new Dictionary<Type, ExplicitProjectionRegistration>();
        var failures = onlyPending ? new Dictionary<Type, Exception>(_explicitFailures) : new Dictionary<Type, Exception>();
        foreach (var (readModelType, projection) in _explicitProjections)
        {
            if (onlyPending && IsAlreadyStaged(readModelType, registrations, failures))
            {
                continue;
            }

            if (IsDiscoveredProjection(readModelType, projection, discoveredHandlers, failures))
            {
                continue;
            }

            try
            {
                registrations[readModelType] = Build(projection, discoveredContainerNames);
            }
#pragma warning disable CA1031 // One unbuildable read model must not be able to take the rest of the read side with it.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                logger.FailedToCreateExplicitProjectionDefinition(readModelType, ex);
                failures[readModelType] = ex;
            }
        }

        return (registrations, failures);
    }

    bool IsDiscoveredProjection(Type readModelType, IExplicitProjection projection, Dictionary<Type, IProjectionHandler> discoveredHandlers, Dictionary<Type, Exception> failures)
    {
        if (!discoveredHandlers.TryGetValue(readModelType, out var discovered)) return false;

        if (!IsSameModelBoundProjection(projection, discovered))
        {
            failures[readModelType] = new ReadModelAlreadyHasProjection(readModelType, discovered.Id, projection.Id);
            logger.FailedToCreateExplicitProjectionDefinition(readModelType, failures[readModelType]);
        }

        return true;
    }

    bool IsAlreadyStaged(Type readModelType, Dictionary<Type, ExplicitProjectionRegistration> registrations, Dictionary<Type, Exception> failures) =>
        registrations.ContainsKey(readModelType) || failures.ContainsKey(readModelType);

    bool IsSameModelBoundProjection(IExplicitProjection projection, IProjectionHandler discovered) =>
        projection.IsModelBound && discovered.Id == projection.Id;

    void WarnAboutRootRemovalViaJoin(Type readModelType, ProjectionDefinition definition)
    {
        var removedWithJoin = RootRemovalViaJoin.EventTypesFor(definition);
        if (removedWithJoin.Count == 0)
        {
            return;
        }

        lock (_warnedAboutRootRemovalViaJoin)
        {
            if (!_warnedAboutRootRemovalViaJoin.Add(readModelType))
            {
                return;
            }
        }

        logger.RootRemovalViaJoinNotSupported(definition.Identifier, readModelType, string.Join(", ", removedWithJoin));
    }

    /// <summary>
    /// Build an explicit projection using its override or the discovered container name for its read model.
    /// </summary>
    /// <param name="projection">The explicit projection to build.</param>
    /// <param name="discoveredContainerNames">The discovered container name overrides by read model type.</param>
    /// <returns>The definition, handler and declared container name override.</returns>
    ExplicitProjectionRegistration Build(IExplicitProjection projection, IReadOnlyDictionary<Type, string> discoveredContainerNames)
    {
        var definition = projection.Build(new(namingPolicy, eventTypes, jsonSerializerOptions, eventStore.Name?.Value, GenerationDelivery));
        ProjectionGenerationDeliveryValidation.Apply(definition, GenerationDelivery);
        WarnAboutRootRemovalViaJoin(projection.ReadModelType, definition);
        var handler = CreateHandler(definition, projection.ReadModelType, projection.ContainerNameOverride ?? discoveredContainerNames.GetValueOrDefault(projection.ReadModelType));
        return new(definition, handler, projection.ContainerNameOverride);
    }

    ProjectionHandler CreateHandler(ProjectionDefinition definition, Type readModelType, string? containerName) =>
        new(eventStore, definition.Identifier, readModelType, containerName ?? namingPolicy.GetReadModelName(readModelType), definition.EventSequenceId);

    /// <summary>
    /// Compose what discovery found with what was registered explicitly into the state everything else reads.
    /// </summary>
    /// <remarks>
    /// Must be called while holding the explicit lock. Every published collection is replaced rather than mutated, so a
    /// reader never sees one half-way through being composed.
    /// </remarks>
    void Compose()
    {
        var handlersByModelType = new Dictionary<Type, IProjectionHandler>(_discoveredHandlersByModelType);
        foreach (var (readModelType, registration) in _explicitRegistrations)
        {
            handlersByModelType[readModelType] = registration.Handler;
        }

        _explicitHandlers = [.. _explicitRegistrations.Values.Select(_ => _.Handler)];
        _handlersByModelType = handlersByModelType;

        var containerNames = new Dictionary<Type, string>(_discoveredContainerNames);
        foreach (var (readModelType, registration) in _explicitRegistrations)
        {
            if (registration.ContainerName is not null)
            {
                containerNames[readModelType] = registration.ContainerName;
            }
        }

        _containerNames = containerNames;
        Definitions = _discoveredDefinitions.AddRange(_explicitRegistrations.Values.Select(_ => _.Definition));
        ArtifactRegistrations = _discoveredArtifactRegistrations
            .AddRange(_explicitRegistrations.Keys.Select(type => new ArtifactRegistration(type, null)))
            .AddRange(_explicitFailures.Select(kvp => new ArtifactRegistration(kvp.Key, kvp.Value)));
    }

    /// <summary>
    /// Builds a definition for every declared fluent projection, isolating the ones that cannot be built.
    /// </summary>
    /// <param name="eventTypes">All the <see cref="IEventTypes"/>.</param>
    /// <param name="fluentArtifacts">The declared fluent projections.</param>
    /// <param name="artifactsActivator"><see cref="IClientArtifactsActivator"/> for activating instances of projections.</param>
    /// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> to use for any JSON serialization.</param>
    /// <returns>The definitions that could be built, and the failure that stopped each one that could not.</returns>
    /// <remarks>
    /// A projection that cannot be built is logged and skipped so that it costs itself and nothing else. The failure is
    /// returned alongside rather than only logged, so that its read model can be told apart from one never declared.
    /// </remarks>
    (Dictionary<Type, ProjectionDefinition> Definitions, Dictionary<Type, Exception> Failures, Dictionary<Type, string> ContainerNames) FindAllProjectionDefinitions(
        IEventTypes eventTypes,
        IEnumerable<FluentProjectionArtifact> fluentArtifacts,
        IClientArtifactsActivator artifactsActivator,
        JsonSerializerOptions jsonSerializerOptions)
    {
        var result = new Dictionary<Type, ProjectionDefinition>();
        var failures = new Dictionary<Type, Exception>();
        var variantDeclarations = new Dictionary<Type, FluentVariantDeclaration>();
        var declaredContainerNames = new Dictionary<Type, string>();
        var context = new ExplicitProjectionContext(namingPolicy, eventTypes, jsonSerializerOptions, eventStore.Name?.Value, GenerationDelivery);
        foreach (var (projectionType, readModelType) in fluentArtifacts)
        {
            var creatorType = typeof(ProjectionDefinitionCreator<>).MakeGenericType(readModelType);
            var method = creatorType.GetMethod(nameof(ProjectionDefinitionCreator<object>.CreateAndDefine), BindingFlags.Public | BindingFlags.Static)!;
            var createProjectionDefinitionResult = (method.Invoke(
                null,
                [
                    projectionType,
                    context,
                    artifactsActivator,
                    variantDeclarations,
                    declaredContainerNames
                ]) as Catch<ProjectionDefinition>)!;
            if (createProjectionDefinitionResult.TryGetException(out var exception))
            {
                logger.FailedToCreateProjectionDefinition(projectionType, exception);
                failures[projectionType] = exception;
                continue;
            }
            result.Add(projectionType, createProjectionDefinitionResult.GetResult());
        }

        VariantReclassifier.CrossWireGroups(result, variantDeclarations);
        ApplyGenerationDelivery(result, failures);

        // An override only means something while the projection that declared it is still defined. Revalidation may have
        // removed that projection, and a stale override must neither leak into the composed container map nor be skipped
        // over when the handler for the read model reports its container.
        var containerNames = result.Keys
            .Where(declaredContainerNames.ContainsKey)
            .GroupBy(type => type.GetReadModelType(), type => declaredContainerNames[type])
            .ToDictionary(group => group.Key, group => group.First());

        return (result, failures, containerNames);
    }

    void ApplyGenerationDelivery(IDictionary<Type, ProjectionDefinition> definitions, IDictionary<Type, Exception> failures)
    {
        foreach (var (type, definition) in definitions.ToArray())
        {
            try
            {
                ProjectionGenerationDeliveryValidation.Apply(definition, GenerationDelivery);
            }
#pragma warning disable CA1031 // One invalid projection must not discard the other definitions.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                logger.FailedToCreateProjectionDefinition(type, exception);
                failures[type] = exception;
                definitions.Remove(type);
            }
        }
    }

    sealed record ExplicitProjectionRegistration(ProjectionDefinition Definition, IProjectionHandler Handler, string? ContainerName);

    static class ProjectionDefinitionCreator<TReadModel>
        where TReadModel : class
    {
        public static Catch<ProjectionDefinition> CreateAndDefine(
            Type type,
            ExplicitProjectionContext context,
            IClientArtifactsActivator artifactsActivator,
            IDictionary<Type, FluentVariantDeclaration> variantDeclarations,
            IDictionary<Type, string> declaredContainerNames)
        {
            try
            {
                var activateArtifactResult = artifactsActivator.ActivateNonDisposable<IProjectionFor<TReadModel>>(type);
                if (activateArtifactResult.TryGetException(out var exception))
                {
                    return exception;
                }

                var builder = new ProjectionBuilderFor<TReadModel>(type.GetProjectionId(), type, context.NamingPolicy, context.EventTypes, context.JsonSerializerOptions)
                {
                    CurrentEventStore = context.EventStoreName,
                    GenerationDelivery = context.GenerationDelivery
                };
                activateArtifactResult.GetResult().Define(builder);
                var definition = builder.Build();

                if (builder.ContainerNameOverride is { } containerName)
                {
                    var existing = declaredContainerNames.Where(declared => declared.Key.GetReadModelType() == typeof(TReadModel)).Select(declared => declared.Value).FirstOrDefault();
                    if (existing is not null && existing != containerName)
                    {
                        throw new ConflictingContainerNamesForReadModel(typeof(TReadModel), existing, containerName);
                    }

                    declaredContainerNames[type] = containerName;
                }

                if (builder.VariantDeclaration is not null)
                {
                    variantDeclarations[type] = builder.VariantDeclaration;
                }

                return definition;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }
    }
}
