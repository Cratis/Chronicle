// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Chronicle.Serverless;
using Cratis.Traces;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Reactors;

/// <summary>
/// Represents an implementation of <see cref="IReactors"/>.
/// </summary>
public partial class Reactors : IReactors, IReactorPartitionRecovery
{
    static readonly Lock _registerLock = new();
    readonly IEventStore _eventStore;
    readonly IEventTypes _eventTypes;
    readonly IClientArtifactsProvider _clientArtifactsProvider;
    readonly IEventSerializer _eventSerializer;
    readonly ICausationManager _causationManager;
    readonly IIdentityProvider _identityProvider;
    readonly IReactorSideEffectHandlers _sideEffectHandlers;
    readonly ILogger<Reactors> _logger;
    readonly ReactorDispatcher _dispatcher;
    readonly IChronicleServicesAccessor _servicesAccessor;
    readonly List<(ReactorId Id, Action<IReactorBuilder> Define)> _pendingDefinitions = [];
    readonly ConditionalWeakTable<ReactorHandler, ObservationReconnectBackoff> _reconnectBackoffs = [];
    readonly ObserverReconnectWave _reconnectWave = new();
    IReadOnlyDictionary<ReactorId, ReactorRegistration> _handlers = FrozenDictionary<ReactorId, ReactorRegistration>.Empty;

    TaskCompletionSource? _registrationPass;
    bool _registered;
    bool _released;

    /// <summary>
    /// Initializes a new instance of the <see cref="Reactors"/> class.
    /// </summary>
    /// <param name="eventStore"><see cref="IEventStore"/> the Reactors belong to.</param>
    /// <param name="eventTypes"><see cref="IEventTypes"/> for resolving event types.</param>
    /// <param name="clientArtifactsProvider"><see cref="IClientArtifactsProvider"/> for getting client artifacts.</param>
    /// <param name="serviceProvider"><see cref="IServiceProvider"/> to get instances of types.</param>
    /// <param name="artifactActivator"><see cref="IClientArtifactsActivator"/> for creating artifact instances.</param>
    /// <param name="middlewaresActivator"><see cref="IReactorMiddlewares"/> to call.</param>
    /// <param name="eventSerializer"><see cref="IEventSerializer"/> for serializing of events.</param>
    /// <param name="causationManager"><see cref="ICausationManager"/> for working with causation.</param>
    /// <param name="identityProvider"><see cref="IIdentityProvider"/> for managing identity context.</param>
    /// <param name="activitySource"><see cref="IActivitySource{T}"/> for tracing reactor event handling.</param>
    /// <param name="sideEffectHandlers"><see cref="IReactorSideEffectHandlers"/> for processing return values as side effects.</param>
    /// <param name="reactorContextValuesBuilder"><see cref="IReactorContextValuesBuilder"/> for resolving append-metadata for side-effect events.</param>
    /// <param name="argumentsResolver"><see cref="IReactorMethodArgumentsResolver"/> for resolving handler method arguments.</param>
    /// <param name="logger"><see cref="ILogger"/> for logging.</param>
    /// <param name="loggerFactory"><see cref="ILoggerFactory"/> for creating loggers.</param>
    public Reactors(
        IEventStore eventStore,
        IEventTypes eventTypes,
        IClientArtifactsProvider clientArtifactsProvider,
        IServiceProvider serviceProvider,
        IClientArtifactsActivator artifactActivator,
        IActivateReactorMiddlewares middlewaresActivator,
        IEventSerializer eventSerializer,
        ICausationManager causationManager,
        IIdentityProvider identityProvider,
        IActivitySource<Reactors> activitySource,
        IReactorSideEffectHandlers sideEffectHandlers,
        IReactorContextValuesBuilder reactorContextValuesBuilder,
        IReactorMethodArgumentsResolver argumentsResolver,
        ILogger<Reactors> logger,
        ILoggerFactory loggerFactory)
        : this(eventStore, eventTypes, clientArtifactsProvider, serviceProvider, artifactActivator, middlewaresActivator, eventSerializer, causationManager, identityProvider, activitySource, sideEffectHandlers, reactorContextValuesBuilder, argumentsResolver, logger, loggerFactory, ClientSpanNames.Legacy)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Reactors"/> class with the selected client span names.
    /// </summary>
    /// <param name="eventStore">The <see cref="IEventStore"/> the reactors belong to.</param>
    /// <param name="eventTypes">The <see cref="IEventTypes"/>.</param>
    /// <param name="clientArtifactsProvider">The <see cref="IClientArtifactsProvider"/>.</param>
    /// <param name="serviceProvider">The <see cref="IServiceProvider"/>.</param>
    /// <param name="artifactActivator">The <see cref="IClientArtifactsActivator"/>.</param>
    /// <param name="middlewaresActivator">The <see cref="IActivateReactorMiddlewares"/>.</param>
    /// <param name="eventSerializer">The <see cref="IEventSerializer"/>.</param>
    /// <param name="causationManager">The <see cref="ICausationManager"/>.</param>
    /// <param name="identityProvider">The <see cref="IIdentityProvider"/>.</param>
    /// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
    /// <param name="sideEffectHandlers">The <see cref="IReactorSideEffectHandlers"/>.</param>
    /// <param name="reactorContextValuesBuilder">The <see cref="IReactorContextValuesBuilder"/>.</param>
    /// <param name="argumentsResolver">The <see cref="IReactorMethodArgumentsResolver"/>.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="loggerFactory">The <see cref="ILoggerFactory"/>.</param>
    /// <param name="spanNames">The <see cref="ClientSpanNames"/> to use for client spans.</param>
    internal Reactors(
        IEventStore eventStore,
        IEventTypes eventTypes,
        IClientArtifactsProvider clientArtifactsProvider,
        IServiceProvider serviceProvider,
        IClientArtifactsActivator artifactActivator,
        IActivateReactorMiddlewares middlewaresActivator,
        IEventSerializer eventSerializer,
        ICausationManager causationManager,
        IIdentityProvider identityProvider,
        IActivitySource<Reactors> activitySource,
        IReactorSideEffectHandlers sideEffectHandlers,
        IReactorContextValuesBuilder reactorContextValuesBuilder,
        IReactorMethodArgumentsResolver argumentsResolver,
        ILogger<Reactors> logger,
        ILoggerFactory loggerFactory,
        ClientSpanNames spanNames)
    {
        _eventStore = eventStore;
        _servicesAccessor = (eventStore.Connection as IChronicleServicesAccessor)!;
        _eventTypes = eventTypes;
        _clientArtifactsProvider = clientArtifactsProvider;
        _eventSerializer = eventSerializer;
        _causationManager = causationManager;
        _identityProvider = identityProvider;
        _sideEffectHandlers = sideEffectHandlers;
        _logger = logger;
        _dispatcher = new ReactorDispatcher(
            eventStore,
            eventTypes,
            serviceProvider,
            artifactActivator,
            middlewaresActivator,
            eventSerializer,
            activitySource,
            sideEffectHandlers,
            reactorContextValuesBuilder,
            argumentsResolver,
            logger,
            loggerFactory)
        {
            SpanNames = spanNames
        };
        _eventStore.Connection.Lifecycle.OnDisconnected += ConnectionDisconnected;
    }

    /// <summary>
    /// Gets the generation delivery policy supplied by the event store.
    /// </summary>
    internal Observation.EventGenerationDelivery GenerationDelivery { get; init; }

    /// <summary>
    /// Gets how the events of reactors are delivered, when supplied by the event store.
    /// </summary>
    internal ObserverDeliveries? Deliveries { get; init; }

    /// <summary>
    /// Gets how many partitions of one reactor are handled at the same time.
    /// </summary>
    internal int MaxConcurrentPartitions { get; init; } = PartitionedDeliveryScheduler.DefaultMaxConcurrentPartitions;

    /// <summary>
    /// Gets or sets which discovered reactor types the event store hosts. In a branch only reactors that opted in for the
    /// branch name run; everywhere else every reactor does.
    /// </summary>
    internal Func<Type, bool> Admits { get; set; } = _ => true;

    /// <summary>Gets the most rejectable deliveries that can be running or queued for one observer.</summary>
    internal int MaxPendingDeliveries { get; init; } = PartitionedDeliveryScheduler.DefaultMaxPendingDeliveries;

    /// <summary>
    /// Gets the delay before a reactor re-registers after its observation stream ended, once the stream had worked.
    /// </summary>
    /// <remarks>Streams that end without having worked back off from this, see <see cref="ObservationReconnectBackoff"/>.</remarks>
    internal TimeSpan ReconnectDelay { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Gets the longest delay before a reactor re-registers, however often its streams end.
    /// </summary>
    internal TimeSpan MaxReconnectDelay { get; init; } = ObservationReconnectBackoff.DefaultMaxDelay;

    /// <summary>
    /// Gets how long an observation stream must stay open to count as having worked.
    /// </summary>
    internal TimeSpan HealthyStreamDuration { get; init; } = ObservationReconnectBackoff.DefaultHealthyStreamDuration;

    /// <summary>
    /// Gets the source of the jitter spreading out reconnecting reactors, a value in [0, 1).
    /// </summary>
    internal Func<double> ReconnectJitter { get; init; } = Random.Shared.NextDouble;

    /// <summary>
    /// Gets how the wait before a reactor re-registers is done. Specs replace this to observe the waits.
    /// </summary>
    internal Func<TimeSpan, CancellationToken, Task> WaitBeforeReconnect { get; init; } = Task.Delay;

    /// <summary>
    /// Gets how the re-registration work is started. Specs replace this to run the work deterministically.
    /// </summary>
    internal Func<Func<Task>, Task> ScheduleReconnectWork { get; init; } = Observation.ObserverDeliveryScope.RunDetached;

    /// <summary>
    /// Gets the current discovered and runtime reactor handlers.
    /// </summary>
    internal IEnumerable<IReactorHandler> Handlers => _handlers.Values.Select(_ => _.Handler);

    /// <summary>Gets the optional connection-wide start pacer.</summary>
    internal ObserverStartPacer? StartPacer { get; init; }

    /// <summary>Gets the lifetime of the client that owns this registry.</summary>
    internal CancellationToken ClientLifetime { get; init; }

    /// <summary>
    /// Gets the reactor delivery shutdown shared by the client's stores, when owned by a client.
    /// </summary>
    internal ReactorDeliveryShutdown? DeliveryShutdown { get; init; }

    /// <inheritdoc/>
    public Task Discover()
    {
        _logger.DiscoverAllReactors();
        lock (_registerLock)
        {
            var reactorTypes = _clientArtifactsProvider.Reactors.Where(Admits).ToArray();
            var runtimeRegistrations = _handlers.Values.Where(_ => _.Handle is not null).ToArray();
            var pendingDefinitions = _pendingDefinitions.Select(_ => Define(_.Id, _.Define)).ToArray();
            var ids = runtimeRegistrations.Select(_ => _.Handler.Id)
                .Concat(pendingDefinitions.Select(_ => _.Id))
                .Concat(reactorTypes.Select(ResolveId));
            var duplicate = ids.GroupBy(_ => _).FirstOrDefault(_ => _.Count() > 1);
            if (duplicate is not null)
            {
                var collidingTypes = reactorTypes.Where(_ => ResolveId(_) == duplicate.Key).Take(2).ToArray();
                if (collidingTypes.Length == 2)
                {
                    throw new ReactorAlreadyRegistered(duplicate.Key, collidingTypes[0], collidingTypes[1]);
                }

                throw new ReactorAlreadyRegistered(duplicate.Key);
            }

            var registrations = reactorTypes.Select(CreateRegistrationFor).ToArray();
            DisconnectHandlers();
            _registered = false;
            _registrationPass = null;
            _handlers = registrations
                .Concat(runtimeRegistrations.Select(RecreateRegistration))
                .Concat(pendingDefinitions.Select(CreateRegistrationFor))
                .ToFrozenDictionary(_ => _.Handler.Id);

            // From here on they are runtime registrations like any other, carried across later discoveries and
            // reconnects by the registrations themselves.
            _pendingDefinitions.Clear();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Register()
    {
        TaskCompletionSource pass;
        (ReactorRegistration Registration, CancellationToken Token)[] starts;
        lock (_registerLock)
        {
            if (_registered || _released)
            {
                return Task.CompletedTask;
            }

            if (_registrationPass is { } existing)
            {
                return existing.Task;
            }

            starts = _handlers.Values.Where(_ => !_.IsRegistered && _.StartState == ObserverStartState.Pending)
                .Select(_ => (_, _.Handler.CancellationToken)).ToArray();
            foreach (var (registration, _) in starts)
            {
                ValidateForOpen(registration.Handler);
            }

            foreach (var (registration, _) in starts)
            {
                registration.StartState = ObserverStartState.Queued;
            }

            pass = _registrationPass = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        _ = FinishRegistrationPass(pass, starts);
        return pass.Task;
    }

    /// <inheritdoc/>
    public async Task<IReactorHandler> Register<TReactor>()
        where TReactor : IReactor
    {
        ReactorRegistration registration;
        CancellationToken cancellationToken;
        lock (_registerLock)
        {
            registration = CreateRegistrationFor(typeof(TReactor));
            cancellationToken = AddRegistration(registration);
        }

        return await StartRuntimeRegistration(registration, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReactorHandler> Register(ReactorId id, Action<IReactorDefinitionBuilder> configure, Func<ReactorEvent, CancellationToken, Task> handle)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ArgumentNullException.ThrowIfNull(handle);
        var builder = new ReactorDefinitionBuilder();
        configure(builder);
        var definition = builder.Build(id);
        ReactorRegistration registration;
        CancellationToken cancellationToken;
        lock (_registerLock)
        {
#pragma warning disable CA2000 // Ownership of the handler transfers to the registration.
            var handler = CreateHandler(id, typeof(object), definition.EventSequenceId, definition.EventTypes);
#pragma warning restore CA2000
            registration = new ReactorRegistration(handler, definition.IsReplayable)
            {
                Tags = [],
                FilterTags = [],
                EventSourceType = EventSourceType.Unspecified,
                EventStreamType = EventStreamType.All,
                Handle = handle
            };
            cancellationToken = AddRegistration(registration);
        }

        return await StartRuntimeRegistration(registration, cancellationToken);
    }

    /// <inheritdoc/>
    public IReactorDefinition Define(ReactorId id, Action<IReactorBuilder> define)
    {
        ArgumentNullException.ThrowIfNull(define);
        var builder = new ReactorBuilder(_eventTypes);
        define(builder);
        return builder.Build(id);
    }

    /// <inheritdoc/>
    public Task<IReactorHandler> Register(ReactorId id, Action<IReactorBuilder> define) => Register(Define(id, define));

    /// <inheritdoc/>
    public async Task<IReactorHandler> Register(IReactorDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ReactorRegistration registration;
        CancellationToken cancellationToken;
        lock (_registerLock)
        {
            registration = CreateRegistrationFor(definition);
            cancellationToken = AddRegistration(registration);
        }

        return await StartRuntimeRegistration(registration, cancellationToken);
    }

    /// <inheritdoc/>
    public void Unregister(ReactorId id)
    {
        lock (_registerLock)
        {
            if (_handlers.TryGetValue(id, out var registration))
            {
                _handlers = _handlers.Where(_ => _.Key != id).ToFrozenDictionary();
                registration.Handler.Disconnect();
                (registration.Handler as IDisposable)?.Dispose();
            }
        }
    }

    /// <inheritdoc/>
    public IReactorHandler GetHandlerFor<TReactor>()
        where TReactor : IReactor => GetHandlerFor(typeof(TReactor));

    /// <inheritdoc/>
    public IReactorHandler GetHandlerById(ReactorId id)
    {
        if (_handlers.TryGetValue(id, out var registration))
        {
            return registration.Handler;
        }

        var response = _servicesAccessor.Services.Reactors.HasReactor(CreateHasReactorRequest(id)).GetAwaiter().GetResult();
        return CreateRemoteHandler(id, response);
    }

    /// <inheritdoc/>
    public async Task<IReactorHandler> GetHandlerById(ReactorId id, CancellationToken cancellationToken)
    {
        if (_handlers.TryGetValue(id, out var registration))
        {
            return registration.Handler;
        }

        var services = await _servicesAccessor.GetServices(cancellationToken);
        try
        {
            var response = await services.Reactors.HasReactor(
                CreateHasReactorRequest(id),
                new CallContext(new CallOptions(cancellationToken: cancellationToken)));
            return CreateRemoteHandler(id, response);
        }
        catch (RpcException exception) when (cancellationToken.IsCancellationRequested && exception.StatusCode is StatusCode.Cancelled or StatusCode.DeadlineExceeded)
        {
            throw new OperationCanceledException(exception.Message, exception, cancellationToken);
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<Observation.FailedPartition>> GetFailedPartitionsFor<TReactor>() =>
        GetFailedPartitionsFor(typeof(TReactor));

    /// <inheritdoc/>
    public Task<IEnumerable<Observation.FailedPartition>> GetFailedPartitionsFor(Type reactorType)
    {
        var handler = GetHandlerFor(reactorType);
        return handler.GetFailedPartitions();
    }

    /// <inheritdoc/>
    public async Task<ReactorPartitionRetryOutcome> RetryFailedPartitionFor(Type reactorType, Partition partition)
    {
        var handler = GetHandlerFor(reactorType);
        var response = await _servicesAccessor.Services.Observers.RetryPartition(new RetryPartition
        {
            EventStore = _eventStore.Name,
            Namespace = _eventStore.Namespace,
            ObserverId = handler.Id,
            EventSequenceId = handler.EventSequenceId,
            Partition = partition
        });

        return response.Outcome.ToClient();
    }

    /// <inheritdoc/>
    public async Task<ReactorPartitionQuarantineClearResult> ClearFailedPartitionQuarantineFor(Type reactorType, Partition partition, bool retryImmediately = true)
    {
        var handler = GetHandlerFor(reactorType);
        var response = await _servicesAccessor.Services.Observers.ClearPartitionQuarantine(new ClearPartitionQuarantine
        {
            EventStore = _eventStore.Name,
            Namespace = _eventStore.Namespace,
            ObserverId = handler.Id,
            EventSequenceId = handler.EventSequenceId,
            Partition = partition,
            RetryImmediately = retryImmediately
        });

        return response.ToClient();
    }

    /// <inheritdoc/>
    public Task<ReactorState> GetStateFor<TReactor>()
        where TReactor : IReactor
    {
        var reactorType = typeof(TReactor);
        var handler = GetHandlerFor(reactorType);
        return handler.GetState();
    }

    /// <inheritdoc/>
    public Task<JobId> Replay<TReactor>()
        where TReactor : IReactor
    {
        var reactorType = typeof(TReactor);
        var handler = GetHandlerFor(reactorType);
        return Replay(handler.Id);
    }

    /// <inheritdoc/>
    public async Task<JobId> Replay(ReactorId reactorId)
    {
        var response = await _servicesAccessor.Services.Observers.Replay(new Replay
        {
            EventStore = _eventStore.Name,
            Namespace = _eventStore.Namespace,
            ObserverId = reactorId,
            EventSequenceId = string.Empty
        });
        return Guid.TryParse(response.JobId, out var value) ? new JobId(value) : JobId.NotSet;
    }

    /// <inheritdoc/>
    public Task<FastForwardResult> FastForward<TReactor>()
        where TReactor : IReactor => FastForward(GetHandlerFor<TReactor>().Id);

    /// <inheritdoc/>
    public Task<FastForwardResult> FastForward(ReactorId reactorId) =>
        ObserverFastForwarder.FastForward(_servicesAccessor.Services.Observers, _eventStore.Name, _eventStore.Namespace, reactorId);

    /// <summary>
    /// Creates a scheduled attempt using the delivery's receipt time and eligibility for early rejection.
    /// </summary>
    /// <param name="events">The received delivery.</param>
    /// <param name="receivedAt">When the delivery reached the client scheduler.</param>
    /// <param name="deliver">The handler for the delivery.</param>
    /// <param name="reject">The response to early rejection.</param>
    /// <returns>The attempt to schedule.</returns>
    internal static DeliveryAttempt CreateDeliveryAttempt(EventsToObserve events, DateTimeOffset receivedAt, Func<Task> deliver, Func<DeliveryRejection, Task> reject) => new(
        deliver,
        events.DeliveryId != 0 && events.ReplayState == ReplayState.None ? reject : null,
        events.DeliverWithinMilliseconds > 0 ? receivedAt.AddMilliseconds(events.DeliverWithinMilliseconds) : null);

    /// <summary>
    /// Add a fluent reactor definition that is built and registered by the next <see cref="Discover"/>.
    /// </summary>
    /// <param name="id">The stable reactor identifier.</param>
    /// <param name="define">Declares the reactor on an <see cref="IReactorBuilder"/>.</param>
    /// <remarks>
    /// This is how a reactor registered while the client is being configured reaches the event store: at that point
    /// the event types it refers to are not known yet, so defining it is left to discovery, which knows them.
    /// </remarks>
    internal void Add(ReactorId id, Action<IReactorBuilder> define)
    {
        lock (_registerLock)
        {
            _pendingDefinitions.Add((id, define));
        }
    }

    /// <summary>
    /// Releases the reactors of an event store whose creation failed and that no caller holds: stops reacting to the
    /// connection lifecycle, closes the observe streams and makes a registration that is still in flight a no-op.
    /// </summary>
    internal void Release()
    {
        lock (_registerLock)
        {
            _released = true;
            _registrationPass = null;
            _eventStore.Connection.Lifecycle.OnDisconnected -= ConnectionDisconnected;
            DisconnectHandlers();
        }
    }

    static void ThrowIfUnknownReactorId(IReactorHandler? handler, ReactorId reactorId)
    {
        if (handler is null)
        {
            throw new UnknownReactorId(reactorId);
        }
    }

    HasReactorRequest CreateHasReactorRequest(ReactorId id) => new()
    {
        EventStore = _eventStore.Name,
        Namespace = _eventStore.Namespace,
        ReactorId = id.Value
    };

    ReactorHandler CreateRemoteHandler(ReactorId id, HasReactorResponse response)
    {
        if (!response.Exists)
        {
            ThrowIfUnknownReactorId(null, id);
        }

        return new ReactorHandler(
            _eventStore,
            id,
            typeof(object),
            new(response.EventSequenceId!),
            [],
            _causationManager,
            _identityProvider);
    }

    ReactorRegistration CreateRegistrationFor(Type reactorType)
    {
        var eventTypes = ReactorInvoker.GetEventTypesFor(_eventStore.EventTypes, reactorType, _sideEffectHandlers);
        ObserverHasOnlyGenerationHandlers.ThrowIfEmpty(reactorType, eventTypes);
#pragma warning disable CA2000 // Ownership of the handler transfers to the registration.
        var handler = CreateHandler(
            ResolveId(reactorType),
            reactorType,
            reactorType.GetEventSequenceId(_eventStore.EventTypes, _eventStore.Name, _sideEffectHandlers, _clientArtifactsProvider),
            eventTypes);
#pragma warning restore CA2000
        var eventSourceFilter = reactorType.GetEventSourceFilter(_eventStore.EventSources);
        return new(handler, !reactorType.IsDefined(typeof(OnceOnlyAttribute), inherit: false))
        {
            Tags = [.. reactorType.GetTags()],
            FilterTags = [.. reactorType.GetFilterTags()],
            EventSourceType = eventSourceFilter.EventSourceType,
            EventStreamType = eventSourceFilter.EventStreamType,
            Handle = null,
            StartAtTail = reactorType.IsDefined(typeof(StartAtTailAttribute), inherit: false)
        };
    }

    ReactorRegistration CreateRegistrationFor(IReactorDefinition definition)
    {
#pragma warning disable CA2000 // Ownership of the handler transfers to the registration.
        var handler = CreateHandler(definition.Id, typeof(object), definition.EventSequenceId, [.. definition.EventTypes]);
#pragma warning restore CA2000
        return new(handler, definition.IsReplayable)
        {
            Tags = [],
            FilterTags = [],
            EventSourceType = EventSourceType.Unspecified,
            EventStreamType = EventStreamType.All,
            Handle = CreateDispatcherFor(definition)
        };
    }

    /// <summary>
    /// Create the callback that turns a delivered event into the object a fluent definition's handlers receive.
    /// </summary>
    /// <param name="definition">The <see cref="IReactorDefinition"/> to dispatch to.</param>
    /// <returns>The callback.</returns>
    /// <remarks>
    /// The event is deserialized in the generation the definition subscribed to, as it is for a discovered reactor, so
    /// a handler always receives the CLR type it was declared for even when the event was appended in another
    /// generation.
    /// </remarks>
    Func<ReactorEvent, CancellationToken, Task> CreateDispatcherFor(IReactorDefinition definition)
    {
        var generations = definition.EventTypes
            .DistinctBy(_ => _.Id)
            .ToDictionary(_ => _.Id, _ => _.Generation);

        return async (delivered, _) =>
        {
            var context = delivered.Context;
            var content = delivered.Content;
            var generation = generations.TryGetValue(context.EventType.Id, out var subscribed) ? subscribed : context.EventType.Generation;
            if (generation != context.EventType.Generation &&
                delivered.GenerationalContent.TryGetValue((int)generation.Value, out var generationalContent))
            {
                content = JsonNode.Parse(generationalContent)!.AsObject();
                context = context with { EventType = context.EventType with { Generation = generation } };
            }

            var eventType = _eventTypes.GetClrTypeFor(context.EventType.Id, context.EventType.Generation);
            var @event = await _eventSerializer.Deserialize(eventType, content);
            await definition.Handle(@event, context);
        };
    }

    ReactorHandler CreateHandler(ReactorId id, Type reactorType, EventSequenceId sequenceId, IEnumerable<EventType> eventTypes)
    {
        var handler = new ReactorHandler(_eventStore, id, reactorType, sequenceId, eventTypes, _causationManager, _identityProvider);
        handler.CancellationToken.Register(() =>
        {
            lock (_registerLock)
            {
                if (_handlers.TryGetValue(id, out var current) && ReferenceEquals(current.Handler, handler))
                {
                    _handlers = _handlers.Where(_ => _.Key != id).ToFrozenDictionary();
                }
            }
        });
        return handler;
    }

    CancellationToken AddRegistration(ReactorRegistration registration)
    {
        var handler = registration.Handler;
        try
        {
            if (_handlers.ContainsKey(handler.Id))
            {
                throw new ReactorAlreadyRegistered(handler.Id);
            }

            ValidateForOpen(handler);
            var cancellationToken = handler.CancellationToken;
            if (_released)
            {
                handler.Disconnect();
                handler.Dispose();
                return cancellationToken;
            }

            registration.StartState = ObserverStartState.Queued;
            _handlers = _handlers.Append(new KeyValuePair<ReactorId, ReactorRegistration>(handler.Id, registration)).ToFrozenDictionary();
            return cancellationToken;
        }
        catch
        {
            handler.Disconnect();
            handler.Dispose();
            throw;
        }
    }

    async Task<IReactorHandler> StartRuntimeRegistration(ReactorRegistration registration, CancellationToken cancellationToken)
    {
        try
        {
            await StartPaced(registration, initial: true, cancellationToken);
            return registration.Handler;
        }
        catch
        {
            lock (_registerLock)
            {
                if (IsCurrentHandler(registration.Handler))
                {
                    var id = registration.Handler.Id;
                    _handlers = _handlers.Where(_ => _.Key != id).ToFrozenDictionary();
                    registration.Handler.Disconnect();
                    registration.Handler.Dispose();
                }
            }

            throw;
        }
    }

    async Task FinishRegistrationPass(TaskCompletionSource pass, (ReactorRegistration Registration, CancellationToken Token)[] starts)
    {
        try
        {
            await Task.WhenAll(starts.Select(_ => StartPaced(_.Registration, initial: true, _.Token)));
            lock (_registerLock)
            {
                if (ReferenceEquals(_registrationPass, pass))
                {
                    _registered = true;
                    _registrationPass = null;
                }

                pass.SetResult();
            }
        }
        catch (Exception ex)
        {
            lock (_registerLock)
            {
                if (ReferenceEquals(_registrationPass, pass))
                {
                    _registrationPass = null;
                }

                pass.SetException(ex);
            }
        }
    }

    Task ConnectionDisconnected()
    {
        lock (_registerLock)
        {
            if (_released)
            {
                return Task.CompletedTask;
            }

            _registered = false;
            _registrationPass = null;
            RecreateHandlersForReconnect();
        }

        return Task.CompletedTask;
    }

    void DisconnectHandlers()
    {
        foreach (var registration in _handlers.Values.ToList())
        {
            registration.Handler.Disconnect();
            (registration.Handler as IDisposable)?.Dispose();
        }
    }

    void RecreateHandlersForReconnect()
    {
        var registrations = _handlers.Values.ToArray();
        DisconnectHandlers();
        foreach (var registration in registrations)
        {
            _logger.ReactorDisconnected(registration.Handler.Id);
        }
        _handlers = registrations.Select(RecreateRegistration).ToFrozenDictionary(_ => _.Handler.Id);
    }

    ReactorRegistration RecreateRegistration(ReactorRegistration registration)
    {
        var handler = registration.Handler;
        return registration with
        {
            Handler = CreateHandler(handler.Id, handler.ReactorType, handler.EventSequenceId, handler.EventTypes),
            StartState = ObserverStartState.Pending
        };
    }

    /// <summary>
    /// Refuses a reactor that resolves to HTTP delivery, which is not available yet.
    /// </summary>
    /// <param name="handler">The <see cref="ReactorHandler"/> being registered.</param>
    /// <exception cref="HttpDeliveryNotAvailable">Thrown when the reactor resolves to HTTP delivery.</exception>
    void ThrowIfDeliveredOverHttp(ReactorHandler handler)
    {
        if (Deliveries?.Resolve(handler.Id.Value, handler.ReactorType) == ObserverDelivery.Http)
        {
            throw new HttpDeliveryNotAvailable([handler.Id.Value]);
        }
    }

    bool IsCurrentHandler(ReactorHandler handler) =>
        _handlers.TryGetValue(handler.Id, out var current) && ReferenceEquals(current.Handler, handler);

    bool IsEnded(CancellationToken handlerToken) =>
        handlerToken.IsCancellationRequested || ClientLifetime.IsCancellationRequested || DeliveryShutdown?.Stopping.IsCancellationRequested == true;

    bool IsStaleReconnect(ReactorHandler handler, CancellationToken cancellationToken) =>
        IsEnded(cancellationToken) || _released || !IsCurrentHandler(handler);

    async Task<ObserverStartState> StartPaced(ReactorRegistration registration, bool initial, CancellationToken cancellationToken)
    {
        var handler = registration.Handler;
        using var startCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, ClientLifetime);
        ObserverStartLease? lease = null;
        try
        {
            if (!initial && !ValidateReconnect(handler, cancellationToken))
            {
                return ObserverStartState.Pending;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var services = initial && StartPacer is null
                ? _servicesAccessor.Services
                : await _servicesAccessor.GetServices(startCancellation.Token);
            if (StartPacer is { } pacer)
            {
                lease = await pacer.Acquire(startCancellation.Token);
            }

            lock (_registerLock)
            {
                if (IsStaleReconnect(handler, cancellationToken))
                {
                    lease?.Return();
                    _logger.SkippingStaleReactorReconnect(handler.Id);
                    return ObserverStartState.Pending;
                }

                if (!initial)
                {
                    _logger.ReconnectingReactor(handler.Id);
                }

                RegisterReactor(registration, services, lease, cancellationToken);
                return registration.StartState = ObserverStartState.Opened;
            }
        }
        catch (OperationCanceledException) when (startCancellation.IsCancellationRequested)
        {
            lease?.Return();
            return ObserverStartState.Pending;
        }
        catch (Exception ex)
        {
            lease?.Return();
            if (RecordOpenFailure(registration, initial, ex, cancellationToken) is { } outcome)
            {
                return outcome;
            }

            throw;
        }
    }

    bool ValidateReconnect(ReactorHandler handler, CancellationToken cancellationToken)
    {
        lock (_registerLock)
        {
            if (IsStaleReconnect(handler, cancellationToken))
            {
                _logger.SkippingStaleReactorReconnect(handler.Id);
                return false;
            }

            ValidateForOpen(handler);
            return true;
        }
    }

    ObserverStartState? RecordOpenFailure(ReactorRegistration registration, bool initial, Exception exception, CancellationToken cancellationToken)
    {
        var handler = registration.Handler;
        lock (_registerLock)
        {
            if (IsStaleReconnect(handler, cancellationToken))
            {
                return ObserverStartState.Pending;
            }

            if (initial && StartPacer is not null && ObserverSubscriptionStart.IsTransient(exception))
            {
                _logger.ReactorReconnectFailed(handler.Id, exception);
                registration.StartState = ObserverStartState.Supervised;
                _ = ScheduleReconnectWork(() => ReconnectUntilRegistered(registration, BackoffFor(handler), cancellationToken));
                return ObserverStartState.Supervised;
            }

            registration.StartState = initial ? ObserverStartState.Pending : ObserverStartState.Supervised;
            return null;
        }
    }

    /// <summary>
    /// Re-registers until it succeeds, is cancelled, replaced or released. A failed re-registration must not be
    /// terminal: the connection can recover while this handler stays disconnected.
    /// </summary>
    /// <param name="registration">The <see cref="ReactorRegistration"/> to register again.</param>
    /// <param name="backoff">The <see cref="ObservationReconnectBackoff"/> that paces the attempts.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> of the handler.</param>
    /// <returns>An awaitable task.</returns>
    async Task ReconnectUntilRegistered(ReactorRegistration registration, ObservationReconnectBackoff backoff, CancellationToken cancellationToken)
    {
        var handler = registration.Handler;
        using var waits = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, ClientLifetime);
        var reopened = false;
        _reconnectWave.Enter();
        try
        {
            while (true)
            {
                try
                {
                    await WaitBeforeReconnect(backoff.NextDelay(), waits.Token);
                    if (IsEnded(cancellationToken))
                    {
                        return;
                    }

                    reopened = await StartPaced(registration, initial: false, cancellationToken) == ObserverStartState.Opened;
                    return;
                }
                catch (OperationCanceledException ex) when (waits.IsCancellationRequested)
                {
                    _logger.RegisteringReactorStreamCancelled(handler.Id, ex);
                    return;
                }
                catch (Exception ex)
                {
                    _logger.ReactorReconnectFailed(handler.Id, ex);
                    if (IsStaleReconnect(handler, cancellationToken))
                    {
                        return;
                    }
                }
            }
        }
        finally
        {
            if (_reconnectWave.Leave(reopened) is { } count)
            {
                _logger.ReactorsReconnected(count);
            }
        }
    }

    RegisterReactor BuildRegisterRequest(ReactorRegistration registration)
    {
        var handler = registration.Handler;
        return new RegisterReactor
        {
            ConnectionId = _eventStore.Connection.Lifecycle.ConnectionId,
            EventStore = _eventStore.Name,
            Namespace = _eventStore.Namespace,
            PageDelivery = ObserverBatchSize.For(handler.ReactorType).ToContract(),
            Reactor = new ReactorDefinition
            {
                GenerationDelivery = (Contracts.Observation.EventGenerationDelivery)GenerationDelivery,
                ReactorId = handler.Id,
                EventSequenceId = handler.EventSequenceId,
                EventTypes = handler.EventTypes.Select(et => new EventTypeWithKeyExpression { EventType = et.ToContract(), Key = WellKnownExpressions.EventSourceId }).ToArray(),
                IsReplayable = registration.IsReplayable,
                IsNotReplayable = !registration.IsReplayable,
                StartAtTail = registration.StartAtTail,
                Tags = registration.Tags,
                Filters = new()
                {
                    FilterTags = registration.FilterTags,
                    EventSourceType = registration.EventSourceType.Value,
                    EventStreamType = registration.EventStreamType.Value
                }
            }
        };
    }

    void ValidateForOpen(ReactorHandler handler)
    {
        ThrowIfDeliveredOverHttp(handler);
        ClientObserverHosting.ThrowIfUnavailable(_eventStore.Connection, "Reactor", () => handler.Id.Value);
        if (GenerationDelivery == Observation.EventGenerationDelivery.Pinned)
        {
            GenerationDeliveryValidation.Validate(handler.EventTypes);
        }
    }

    ObservationReconnectBackoff BackoffFor(ReactorHandler handler) =>
        _reconnectBackoffs.GetValue(handler, _ => new(ReconnectDelay, MaxReconnectDelay, HealthyStreamDuration, TimeProvider.System, ReconnectJitter));

    void RegisterReactor(ReactorRegistration registration, IServices services, ObserverStartLease? lease, CancellationToken cancellationToken)
    {
        var handler = registration.Handler;
        _logger.RegisteringReactor(handler.Id);
        var request = BuildRegisterRequest(registration);
        ConnectionId connectionId = request.ConnectionId;

#pragma warning disable CA2000 // Dispose objects before losing scope
        var messages = new SerializedMessages<ReactorMessage>(new(new(request)));
#pragma warning restore CA2000 // Dispose objects before losing scope
#pragma warning disable CA2000 // Dispose objects before losing scope
        var scheduler = new PartitionedDeliveryScheduler(MaxConcurrentPartitions, MaxPendingDeliveries, TimeProvider.System);
#pragma warning restore CA2000 // Dispose objects before losing scope
#if CHRONICLE_ROLLING_DIAGNOSTICS
        var diagnostic = ReactorsDeliveryDiagnosticsLogging.Open(_logger);
#endif
        var backoff = BackoffFor(handler);
        backoff.StreamOpened();
        using var start = new ObserverSubscriptionStart(lease, messages, scheduler);
        var eventsToObserve = services.Reactors.Observe(messages.Messages, cancellationToken);

        // Re-establish the observation after the stream ends. A cross-store
        // (inbox) reactor's stream can be CLOSED by the kernel rather than tailed
        // forever, so onCompleted fires with no error — without re-subscribing
        // there, the reactor silently goes Disconnected and never recovers until
        // the whole client reconnects (which is why cross-service invite accepts
        // stranded). The delay avoids a hot loop if the stream keeps ending, and backs off while it does.
        void ScheduleReconnect()
        {
            if (IsEnded(cancellationToken))
            {
                return;
            }

            _ = ScheduleReconnectWork(async () =>
            {
                try
                {
                    await scheduler.DrainAndDispose();
                }
                catch (Exception ex)
                {
                    _logger.ReactorReconnectFailed(handler.Id, ex);
                }

                await ReconnectUntilRegistered(registration, backoff, cancellationToken);
            });
        }

        // Set by the stream itself and not by the scheduler, which already stops while the stream can still be open.
        // Set before the end is handled below, because the client can stop meanwhile. Finally covers a disposed subscription.
        var streamHasEnded = false;

        // https://github.com/dotnet/reactive/issues/459
        var subscription = eventsToObserve
            .Do(
                static _ => { },
                _ => Volatile.Write(ref streamHasEnded, true),
                () => Volatile.Write(ref streamHasEnded, true))
            .Finally(() => Volatile.Write(ref streamHasEnded, true))
            .Where(_ => !IsEnded(cancellationToken))
            .Select(events =>
            {
                var receivedAt = TimeProvider.System.GetUtcNow();
                lease?.Release();
                backoff.StreamDelivered();
#if CHRONICLE_ROLLING_DIAGNOSTICS
                var batch = ReactorsDeliveryDiagnosticsLogging.NextBatch(_logger, diagnostic.Stream, ref diagnostic.Batch, events);
#endif
                Task Deliver() => RunDelivery(Dispatch, cancellationToken);

                async Task Dispatch(CancellationToken deliveryToken)
                {
#if CHRONICLE_ROLLING_DIAGNOSTICS
                    await ObserverMethod(messages, registration, (events, diagnostic.Stream, batch), deliveryToken);
#else
                    await ObserverMethod(messages, registration, events, deliveryToken);
#endif
                    _logger.EventHandlingCompleted(handler.Id);
                }

                var isBarrier = events.ReplayState is ReplayState.BeginReplay or ReplayState.EndReplay;
                var partition = events.SchedulingPartition();
                var attempt = CreateDeliveryAttempt(events, receivedAt, Deliver, Reject);
                return TrackDelivery(
                    attempt.StaleAt,
                    () => isBarrier || partition is null ? scheduler.ScheduleBarrier(attempt) : scheduler.Schedule(partition, attempt),
                    () => !Volatile.Read(ref streamHasEnded)).ToObservable();

                Task Reject(DeliveryRejection rejection)
                {
                    if (!IsEnded(cancellationToken))
                    {
                        _logger.ReactorDeliveryRejected(handler.Id, partition ?? events.Partition ?? string.Empty, rejection);
                        _dispatcher.Reject(events, rejection, result => messages.Publish(new(new(result))));
                    }
                    return Task.CompletedTask;
                }
            })
            .Merge()
            .Subscribe(
                _ => { },
                ex =>
                {
                    lease?.Release();
                    if (start.DeferError(ex))
                    {
                        if (!IsEnded(cancellationToken))
                        {
                            ObserverSubscriptionStart.ReportConnectionFailure(_eventStore.Connection, connectionId, ex);
                        }

                        return;
                    }

                    scheduler.Stop();
                    var errorKind = IsEnded(cancellationToken) ? KernelConnectionErrorKind.Cancelled : ex.ClassifyStreamError();
#if CHRONICLE_ROLLING_DIAGNOSTICS
                    ReactorsDeliveryDiagnosticsLogging.StreamError(_logger, diagnostic.Stream, errorKind == KernelConnectionErrorKind.Cancelled);
#endif
                    if (errorKind == KernelConnectionErrorKind.Cancelled)
                    {
                        _logger.RegisteringReactorStreamCancelled(handler.Id, ex);
                        messages.Dispose();
                        _ = scheduler.DrainAndDispose();
                        return;
                    }

                    // The kernel is stopping or unreachable. This stays a Warning however long it lasts: a kernel that
                    // stays away is reported at Error by the connection watchdog on every failed reconnect attempt.
                    if (errorKind == KernelConnectionErrorKind.ConnectionLost)
                    {
                        _logger.ReactorStreamLostConnection(handler.Id, ex);
                        messages.Dispose();
                        ScheduleReconnect();
                        return;
                    }

                    // The kernel lost this client's registration. Retrying the same stream with the same connection id
                    // can never work, so reconnect the whole client, which re-registers every reactor.
                    if (errorKind is KernelConnectionErrorKind.SessionLost or KernelConnectionErrorKind.ConnectionRefused)
                    {
                        _logger.ReactorStreamLostConnection(handler.Id, ex);
                        messages.Dispose();
                        _ = scheduler.DrainAndDispose();
                        _eventStore.Connection.ReportSessionLost(connectionId);
                        return;
                    }

                    LogStreamFailure(handler, backoff, errorKind, ex);
                    messages.Dispose();
                    ScheduleReconnect();
                },
                () =>
                {
                    lease?.Release();
                    scheduler.Stop();
#if CHRONICLE_ROLLING_DIAGNOSTICS
                    ReactorsDeliveryDiagnosticsLogging.Record(_logger, 2, diagnostic.Stream);
#endif
                    _logger.RegisteringReactorStreamCompleted(handler.Id);
                    messages.Dispose();
                    ScheduleReconnect();
                });
        start.Opened(subscription);
        _logger.ReactorObservationSubscribed(handler.Id);
    }

    Task TrackDelivery(DateTimeOffset? deadline, Func<Task> schedule, Func<bool> isAwaited) =>
        DeliveryShutdown is { } shutdown ? shutdown.Track(deadline, schedule, isAwaited) : schedule();

    Task RunDelivery(Func<CancellationToken, Task> dispatch, CancellationToken cancellationToken) =>
        DeliveryShutdown is { } shutdown ? shutdown.Run(dispatch, cancellationToken) : dispatch(cancellationToken);

    void LogStreamFailure(ReactorHandler handler, ObservationReconnectBackoff backoff, KernelConnectionErrorKind errorKind, Exception exception)
    {
        if (errorKind != KernelConnectionErrorKind.StoreAccessRefused)
        {
            _logger.RegisteringReactorFailed(handler.Id, new ReactorObservationStreamFailed(handler.Id, exception));
        }
        else if (backoff.FirstStoreAccessRefusal())
        {
            _logger.ReactorStoreAccessRefused(handler.Id, _eventStore.Name);
        }
    }

#if CHRONICLE_ROLLING_DIAGNOSTICS
    Task ObserverMethod(SerializedMessages<ReactorMessage> messages, ReactorRegistration registration, (EventsToObserve Events, Guid Stream, long Batch) delivery, CancellationToken cancellationToken) =>
        _dispatcher.Dispatch(registration.Handler, registration.Handle, delivery.Events, _eventStore.Namespace, result => messages.Publish(new(new(result))), cancellationToken, delivery.Stream, delivery.Batch);
#else
    Task ObserverMethod(SerializedMessages<ReactorMessage> messages, ReactorRegistration registration, EventsToObserve events, CancellationToken cancellationToken) =>
        _dispatcher.Dispatch(registration.Handler, registration.Handle, events, _eventStore.Namespace, result => messages.Publish(new(new(result))), cancellationToken);
#endif

    sealed record ReactorRegistration(ReactorHandler Handler, bool IsReplayable)
    {
        /// <summary>
        /// Gets the tags attached to the reactor.
        /// </summary>
        public required string[] Tags { get; init; }

        /// <summary>
        /// Gets the tags used to filter events.
        /// </summary>
        public required string[] FilterTags { get; init; }

        /// <summary>
        /// Gets the event source type filter.
        /// </summary>
        public required EventSourceType EventSourceType { get; init; }

        /// <summary>
        /// Gets the event stream type filter.
        /// </summary>
        public required EventStreamType EventStreamType { get; init; }

        /// <summary>
        /// Gets the callback for a runtime registration.
        /// </summary>
        public Func<ReactorEvent, CancellationToken, Task>? Handle { get; init; }

        /// <summary>
        /// Gets whether observation starts at the tail.
        /// </summary>
        public bool StartAtTail { get; init; }

        /// <summary>
        /// Gets whether the local stream opened on the current connection.
        /// </summary>
        public bool IsRegistered => StartState == ObserverStartState.Opened;

        /// <summary>The state of the current connection's stream start.</summary>
        public ObserverStartState StartState { get; set; }
    }
}
