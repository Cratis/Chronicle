// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Serverless;
using Cratis.Chronicle.Transactions;
using Cratis.Serialization;
using Cratis.Traces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Reducers;

/// <summary>
/// Represents an implementation of <see cref="IReducers"/>.
/// </summary>
public partial class Reducers : IReducers
{
    static readonly ConcurrentDictionary<Type, Lazy<string>> _fingerprints = new();
    readonly IChronicleServicesAccessor _servicesAccessor;
    readonly IEventStore _eventStore;
    readonly IClientArtifactsProvider _clientArtifacts;
    readonly IServiceProvider _serviceProvider;
    readonly IClientArtifactsActivator _artifactActivator;
    readonly IReducerValidator _reducerValidator;
    readonly IEventTypes _eventTypes;
    readonly INamingPolicy _namingPolicy;
    readonly JsonSerializerOptions _jsonSerializerOptions;
    readonly ReducerDispatcher _dispatcher;
    readonly ILogger<Reducers> _logger;
    readonly IReducerObservers _reducerObservers;
    readonly ConditionalWeakTable<IReducerHandler, ObservationReconnectBackoff> _reconnectBackoffs = [];
    readonly ObserverReconnectWave _reconnectWave = new();
    readonly ConditionalWeakTable<IReducerHandler, ReducerStart> _starts = new();
    IReadOnlyDictionary<Type, IReducerHandler> _handlersByType = FrozenDictionary<Type, IReducerHandler>.Empty;
    IReadOnlyDictionary<Type, IReducerHandler> _handlersByModelType = FrozenDictionary<Type, IReducerHandler>.Empty;

    TaskCompletionSource? _registrationPass;
    bool _registered;
    bool _released;
    long _lastStream;

    /// <summary>
    /// Initializes a new instance of the <see cref="Reducers"/> class.
    /// </summary>
    /// <param name="eventStore"><see cref="IEventStore"/> the reducers belong to.</param>
    /// <param name="clientArtifacts"><see cref="IClientArtifactsProvider"/> for discovery.</param>
    /// <param name="serviceProvider"><see cref="IServiceProvider"/> to get instances of types.</param>
    /// <param name="artifactActivator"><see cref="IClientArtifactsActivator"/> for creating artifact instances.</param>
    /// <param name="reducerValidator"><see cref="IReducerValidator"/> for validating reducer types.</param>
    /// <param name="eventTypes">Registered <see cref="IEventTypes"/>.</param>
    /// <param name="namingPolicy"><see cref="INamingPolicy"/> for converting names during serialization.</param>
    /// <param name="jsonSerializerOptions"><see cref="JsonSerializerOptions"/> for JSON serialization.</param>
    /// <param name="identityProvider"><see cref="IIdentityProvider"/> for managing identity context.</param>
    /// <param name="reducerObservers"><see cref="IReducerObservers"/> for managing reducer observers.</param>
    /// <param name="activitySource"><see cref="IActivitySource{T}"/> for tracing reducer event handling.</param>
    /// <param name="logger"><see cref="ILogger"/> for logging.</param>
    public Reducers(
        IEventStore eventStore,
        IClientArtifactsProvider clientArtifacts,
        IServiceProvider serviceProvider,
        IClientArtifactsActivator artifactActivator,
        IReducerValidator reducerValidator,
        IEventTypes eventTypes,
        INamingPolicy namingPolicy,
        JsonSerializerOptions jsonSerializerOptions,
        IIdentityProvider identityProvider,
        IReducerObservers reducerObservers,
        IActivitySource<Reducers> activitySource,
        ILogger<Reducers> logger)
        : this(eventStore, clientArtifacts, serviceProvider, artifactActivator, reducerValidator, eventTypes, namingPolicy, jsonSerializerOptions, identityProvider, reducerObservers, activitySource, logger, ClientSpanNames.Legacy)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Reducers"/> class with the selected client span names.
    /// </summary>
    /// <param name="eventStore">The <see cref="IEventStore"/> the reducers belong to.</param>
    /// <param name="clientArtifacts">The <see cref="IClientArtifactsProvider"/>.</param>
    /// <param name="serviceProvider">The <see cref="IServiceProvider"/>.</param>
    /// <param name="artifactActivator">The <see cref="IClientArtifactsActivator"/>.</param>
    /// <param name="reducerValidator">The <see cref="IReducerValidator"/>.</param>
    /// <param name="eventTypes">The <see cref="IEventTypes"/>.</param>
    /// <param name="namingPolicy">The <see cref="INamingPolicy"/>.</param>
    /// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/>.</param>
    /// <param name="identityProvider">The <see cref="IIdentityProvider"/>.</param>
    /// <param name="reducerObservers">The <see cref="IReducerObservers"/>.</param>
    /// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="spanNames">The <see cref="ClientSpanNames"/> to use for client spans.</param>
    internal Reducers(
        IEventStore eventStore,
        IClientArtifactsProvider clientArtifacts,
        IServiceProvider serviceProvider,
        IClientArtifactsActivator artifactActivator,
        IReducerValidator reducerValidator,
        IEventTypes eventTypes,
        INamingPolicy namingPolicy,
        JsonSerializerOptions jsonSerializerOptions,
        IIdentityProvider identityProvider,
        IReducerObservers reducerObservers,
        IActivitySource<Reducers> activitySource,
        ILogger<Reducers> logger,
        ClientSpanNames spanNames)
    {
        _eventStore = eventStore;
        _servicesAccessor = (eventStore.Connection as IChronicleServicesAccessor)!;
        _clientArtifacts = clientArtifacts;
        _serviceProvider = serviceProvider;
        _artifactActivator = artifactActivator;
        _reducerValidator = reducerValidator;
        _eventTypes = eventTypes;
        _namingPolicy = namingPolicy;
        _jsonSerializerOptions = jsonSerializerOptions;
        _reducerObservers = reducerObservers;
        _logger = logger;
        _dispatcher = new ReducerDispatcher(
            eventStore,
            serviceProvider,
            artifactActivator,
            eventTypes,
            jsonSerializerOptions,
            identityProvider,
            activitySource,
            logger)
        {
            SpanNames = spanNames
        };
        _eventStore.Connection.Lifecycle.OnDisconnected += ConnectionDisconnected;
    }

    /// <summary>
    /// Gets the fallback monitor used by native registries on custom stores.
    /// The shared ownership monitor also serializes registration, reconnect and cancellation writes; no second lock is acquired.
    /// </summary>
    internal object ReadModelOwnershipSync { get; } = new();

    /// <summary>
    /// Gets or sets store-independent discovery reuse for testing catalogs.
    /// </summary>
    internal Func<Func<IReadOnlyList<ReducerDescriptor>>, IReadOnlyList<ReducerDescriptor>>? DiscoverDescriptors { get; set; }

    /// <summary>
    /// Gets the generation delivery policy supplied by the event store.
    /// </summary>
    internal Observation.EventGenerationDelivery GenerationDelivery { get; init; }

    /// <summary>
    /// Gets how the events of reducers are delivered, when supplied by the event store.
    /// </summary>
    internal ObserverDeliveries? Deliveries { get; init; }

    /// <summary>
    /// Gets how many partitions of one reducer are handled at the same time.
    /// </summary>
    internal int MaxConcurrentPartitions { get; init; } = PartitionedDeliveryScheduler.DefaultMaxConcurrentPartitions;

    /// <summary>Gets the most rejectable deliveries that can be running or queued for one observer.</summary>
    internal int MaxPendingDeliveries { get; init; } = PartitionedDeliveryScheduler.DefaultMaxPendingDeliveries;

    /// <summary>
    /// Gets the delay before a reducer re-registers after its observation stream ended, once the stream had worked.
    /// </summary>
    /// <remarks>Streams that end without having worked back off from this, see <see cref="ObservationReconnectBackoff"/>.</remarks>
    internal TimeSpan ReconnectDelay { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Gets the longest delay before a reducer re-registers, however often its streams end.
    /// </summary>
    internal TimeSpan MaxReconnectDelay { get; init; } = ObservationReconnectBackoff.DefaultMaxDelay;

    /// <summary>
    /// Gets how long an observation stream must stay open to count as having worked.
    /// </summary>
    internal TimeSpan HealthyStreamDuration { get; init; } = ObservationReconnectBackoff.DefaultHealthyStreamDuration;

    /// <summary>
    /// Gets the source of the jitter spreading out reconnecting reducers, a value in [0, 1).
    /// </summary>
    internal Func<double> ReconnectJitter { get; init; } = Random.Shared.NextDouble;

    /// <summary>
    /// Gets how the wait before a reducer re-registers is done. Specs replace this to observe the waits.
    /// </summary>
    internal Func<TimeSpan, CancellationToken, Task> WaitBeforeReconnect { get; init; } = Task.Delay;

    /// <summary>
    /// Gets how the re-registration work is started. Specs replace this to run the work deterministically.
    /// </summary>
    internal Func<Func<Task>, Task> ScheduleReconnectWork { get; init; } = Observation.ObserverDeliveryScope.RunDetached;

    /// <summary>Gets the optional connection-wide start pacer.</summary>
    internal ObserverStartPacer? StartPacer { get; init; }

    /// <summary>Gets the lifetime of the client that owns this registry.</summary>
    internal CancellationToken ClientLifetime { get; init; }

    /// <summary>Gets the shared in-flight delivery tracker; once stopping, no further deliveries are admitted.</summary>
    internal ReactorDeliveryShutdown? DeliveryShutdown { get; init; }

    /// <inheritdoc/>
    public Task Discover()
    {
        lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
        {
            return DiscoverCore();
        }
    }

    /// <inheritdoc/>
    public Task Register()
    {
        TaskCompletionSource pass;
        ReducerStart[] starts;
        lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
        {
            if (_registered || _released)
            {
                return Task.CompletedTask;
            }

            if (_registrationPass is { } existing)
            {
                return existing.Task;
            }

            _logger.RegisterReducers();
            try
            {
                starts = _handlersByModelType.Values.Where(_ => _.IsActive).Select(StartFor)
                    .Where(_ => _.State == ObserverStartState.Pending && ValidateWhenDispatchable(_.Handler)).ToArray();
            }
            catch (Exception ex)
            {
                return Task.FromException(ex);
            }

            foreach (var start in starts)
            {
                start.State = ObserverStartState.Queued;
            }

            pass = _registrationPass = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        _ = FinishRegistrationPass(pass, starts);
        return pass.Task;
    }

    /// <inheritdoc/>
    public Task<IReducerHandler> Register<TReducer, TReadModel>()
        where TReducer : IReducerFor<TReadModel>
        where TReadModel : class => RegisterRuntimeReducer(typeof(TReducer), typeof(TReadModel), isSelfReducing: false);

    /// <inheritdoc/>
    public IEnumerable<IReducerHandler> GetAllHandlers() => _handlersByModelType.Values;

    /// <inheritdoc/>
    public IReducerHandler GetHandlerById(ReducerId reducerId)
    {
        var reducer = _handlersByModelType.Values.SingleOrDefault(_ => _.Id == reducerId);
        ReducerDoesNotExist.ThrowIfDoesNotExist(reducerId, reducer);
        return reducer!;
    }

    /// <inheritdoc/>
    public IReducerHandler GetHandlerFor(Type reducerType)
    {
        ThrowIfTypeIsNotAReducer(reducerType);
        return _handlersByType[reducerType];
    }

    /// <inheritdoc/>
    public IReducerHandler GetHandlerFor<TReducer>()
        where TReducer : IReducer => GetHandlerFor(typeof(TReducer));

    /// <inheritdoc/>
    public Type GetClrType(ReducerId reducerId)
    {
        var reducer = _handlersByModelType.SingleOrDefault(_ => _.Value.Id == reducerId);
        ReducerDoesNotExist.ThrowIfDoesNotExist(reducerId, reducer.Value);
        return reducer.Key;
    }

    /// <inheritdoc/>
    public IReducerHandler GetHandlerForReadModelType(Type readModelType) => _handlersByModelType[readModelType];

    /// <inheritdoc/>
    public bool HasReducerFor(Type readModelType) => _handlersByModelType.ContainsKey(readModelType);

    /// <inheritdoc/>
    public bool HasFor<TReadModel>() => HasFor(typeof(TReadModel));

    /// <inheritdoc/>
    public bool HasFor(Type readModelType) => _handlersByModelType.ContainsKey(readModelType);

    /// <inheritdoc/>
    public Task<IEnumerable<Observation.FailedPartition>> GetFailedPartitionsFor<TReducer>()
        where TReducer : IReducer =>
            GetFailedPartitionsFor(typeof(TReducer));

    /// <inheritdoc/>
    public Task<IEnumerable<Observation.FailedPartition>> GetFailedPartitionsFor(Type reducerType)
    {
        var handler = GetHandlerFor(reducerType);
        return handler.GetFailedPartitions();
    }

    /// <inheritdoc/>
    public Task<ReducerState> GetStateFor<TReducer>()
        where TReducer : IReducer
    {
        var reducerType = typeof(TReducer);
        var handler = _handlersByType[reducerType];
        return handler.GetState();
    }

    /// <inheritdoc/>
    public Task<JobId> Replay<TReducer>()
        where TReducer : IReducer
    {
        var reducerType = typeof(TReducer);
        var handler = _handlersByType[reducerType];
        return Replay(handler.Id);
    }

    /// <inheritdoc/>
    public async Task<JobId> Replay(ReducerId reducerId)
    {
        var response = await _servicesAccessor.Services.Observers.Replay(new()
        {
            EventStore = _eventStore.Name,
            Namespace = _eventStore.Namespace,
            ObserverId = reducerId,
            EventSequenceId = string.Empty
        });
        return Guid.TryParse(response.JobId, out var value) ? new JobId(value) : JobId.NotSet;
    }

    /// <inheritdoc/>
    public Task<FastForwardResult> FastForward<TReducer>()
        where TReducer : IReducer => FastForward(_handlersByType[typeof(TReducer)].Id);

    /// <inheritdoc/>
    public Task<FastForwardResult> FastForward(ReducerId reducerId) =>
        ObserverFastForwarder.FastForward(_servicesAccessor.Services.Observers, _eventStore.Name, _eventStore.Namespace, reducerId);

    /// <inheritdoc/>
    public async Task<object?> GetInstanceById(Type readModelType, ReadModelKey readModelKey)
    {
        ReadProtectionGuard.Read(nameof(GetInstanceById));
        var handler = GetHandlerForReadModelType(readModelType);
        var filter = ObserverEventFilter.For(handler.ReducerType, _eventStore.EventSources);
        var events = (await _eventStore
            .GetEventSequence(handler.EventSequenceId)
            .GetForEventSourceIdAndEventTypes((EventSourceId)readModelKey.Value, handler.EventTypes))
            .Where(@event => filter.Matches(@event.Context)).ToList();

        if (events.Count == 0)
        {
            return null;
        }

        var reduceResult = await handler.Invoker.Invoke(
            _serviceProvider,
            events
                .OrderBy(@event => @event.Context.SequenceNumber)
                .Select(@event => new EventAndContext(@event.Content, @event.Context)),
            null);

        if (!reduceResult.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to reduce read model '{readModelType.Name}'. {string.Join(Environment.NewLine, reduceResult.ErrorMessages)}");
        }

        return reduceResult.ReadModelState;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<object>> GetInstances(Type readModelType, EventCount? eventCount = null)
    {
        ReadProtectionGuard.Read(nameof(GetInstances));
        var handler = GetHandlerForReadModelType(readModelType);
        var events = await _eventStore
            .GetEventSequence(handler.EventSequenceId)
            .GetFromSequenceNumber(EventSequenceNumber.First, filterEventTypes: handler.EventTypes);

        var orderedEvents = events.OrderBy(_ => _.Context.SequenceNumber);
        IEnumerable<AppendedEvent> eventsToReduce = eventCount is { Value: not ulong.MaxValue }
            ? orderedEvents.Take(eventCount.Value > int.MaxValue ? int.MaxValue : (int)eventCount.Value).ToList()
            : orderedEvents;

        var filter = ObserverEventFilter.For(handler.ReducerType, _eventStore.EventSources);
        var result = new List<object>();
        foreach (var eventsForEventSource in eventsToReduce
                     .Where(@event => filter.Matches(@event.Context))
                     .GroupBy(_ => _.Context.EventSourceId)
                     .Select(group => group.ToList()))
        {
            var reduceResult = await handler.Invoker.Invoke(
                _serviceProvider,
                eventsForEventSource.Select(@event => new EventAndContext(@event.Content, @event.Context)),
                null);

            if (!reduceResult.IsSuccess)
            {
                throw new InvalidOperationException($"Failed to reduce read model '{readModelType.Name}'. {string.Join(Environment.NewLine, reduceResult.ErrorMessages)}");
            }

            if (reduceResult.ReadModelState is not null)
            {
                result.Add(reduceResult.ReadModelState);
            }
        }

        return result;
    }

    /// <summary>
    /// Creates a scheduled attempt using the delivery's receipt time and eligibility for early rejection.
    /// </summary>
    /// <param name="events">The received delivery.</param>
    /// <param name="receivedAt">When the delivery reached the client scheduler.</param>
    /// <param name="deliver">The handler for the delivery.</param>
    /// <param name="reject">The response to early rejection.</param>
    /// <returns>The attempt to schedule.</returns>
    internal static DeliveryAttempt CreateDeliveryAttempt(ReduceOperationMessage events, DateTimeOffset receivedAt, Func<Task> deliver, Func<DeliveryRejection, Task> reject) => new(
        deliver,
        events.DeliveryId != 0 && events.ReplayState == ReplayState.None ? reject : null,
        events.DeliverWithinMilliseconds > 0 ? receivedAt.AddMilliseconds(events.DeliverWithinMilliseconds) : null);

    /// <summary>
    /// Releases the reducers of an event store whose creation failed and that no caller holds: stops reacting to the
    /// connection lifecycle, closes the observe streams and makes a registration that is still in flight a no-op.
    /// </summary>
    internal void Release()
    {
        lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
        {
            _released = true;
            _registrationPass = null;
            _eventStore.Connection.Lifecycle.OnDisconnected -= ConnectionDisconnected;
            DisconnectHandlers();
        }
    }

    /// <summary>
    /// Get snapshots for a reduced read model by its key.
    /// </summary>
    /// <typeparam name="TReadModel">Type of the read model.</typeparam>
    /// <param name="readModelKey">The <see cref="ReadModelKey"/> to get snapshots for.</param>
    /// <returns>Collection of <see cref="ReadModelSnapshot{TReadModel}"/>.</returns>
    internal async Task<IEnumerable<ReadModelSnapshot<TReadModel>>> GetSnapshotsById<TReadModel>(ReadModelKey readModelKey)
    {
        var readModelType = typeof(TReadModel);
        var handler = GetHandlerForReadModelType(readModelType);

        var response = await _servicesAccessor.Services.ReadModelExplorer.AllSnapshotsForReadModel(
            new Contracts.ReadModelExplorer.AllSnapshotsForReadModelRequest
            {
                EventStore = _eventStore.Name,
                Namespace = _eventStore.Namespace,
                ReadModel = readModelType.GetReadModelIdentifier(),
                ReadModelKey = readModelKey,
                EventSequenceId = handler.EventSequenceId
            });

        return response.EnsureSuccess().Select(snapshot => new ReadModelSnapshot<TReadModel>(
            JsonSerializer.Deserialize<TReadModel>(snapshot.Instance, _jsonSerializerOptions)!,
            snapshot.Events.ToClient(_eventStore.Name, _eventStore.Namespace, _eventTypes, _jsonSerializerOptions),
            snapshot.Occurred,
            snapshot.CorrelationId)).ToList();
    }

    async Task<IReducerHandler> RegisterRuntimeReducer(Type reducerType, Type modelType, bool isSelfReducing)
    {
        ReducerStart start;
        bool shouldStart;
        lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
        {
            ReadModelBuilderOwnership.Validate(_eventStore, _clientArtifacts, Catalog, modelType, reducerType, isSelfReducing);
            var handler = CreateHandlerFor(reducerType, modelType);
            try
            {
                shouldStart = ValidateWhenDispatchable(handler);
                start = StartFor(handler);
                if (_released)
                {
                    handler.Disconnect();
                    handler.Dispose();
                    return handler;
                }

                var handlersByType = new Dictionary<Type, IReducerHandler>(_handlersByType) { { reducerType, handler } }.ToFrozenDictionary();
                var handlersByModelType = new Dictionary<Type, IReducerHandler>(_handlersByModelType) { { modelType, handler } }.ToFrozenDictionary();
                _handlersByType = handlersByType;
                _handlersByModelType = handlersByModelType;
                if (shouldStart)
                {
                    start.State = ObserverStartState.Queued;
                }
            }
            catch
            {
                handler.Disconnect();
                handler.Dispose();
                throw;
            }
        }

        try
        {
            if (shouldStart)
            {
                await StartPaced(start, initial: true);
            }

            return start.Handler;
        }
        catch
        {
            lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
            {
                if (IsCurrent(start.Handler))
                {
                    _handlersByType = _handlersByType.Where(_ => !ReferenceEquals(_.Value, start.Handler)).ToFrozenDictionary();
                    _handlersByModelType = _handlersByModelType.Where(_ => !ReferenceEquals(_.Value, start.Handler)).ToFrozenDictionary();
                    start.Handler.Disconnect();
                    (start.Handler as IDisposable)?.Dispose();
                }
            }

            throw;
        }
    }

    async Task FinishRegistrationPass(TaskCompletionSource pass, ReducerStart[] starts)
    {
        try
        {
            await Task.WhenAll(starts.Select(_ => StartPaced(_, initial: true)));
            lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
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
            lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
            {
                if (ReferenceEquals(_registrationPass, pass))
                {
                    _registrationPass = null;
                }

                pass.SetException(ex);
            }
        }
    }

    Task DiscoverCore()
    {
        DisconnectHandlers();
        _registered = false;
        _registrationPass = null;
        _handlersByType = DiscoverDescriptors is { } discover
            ? discover(() => _clientArtifacts.Reducers.Where(IsDiscoverable).Select(Catalog.Get).ToArray())
                .ToFrozenDictionary(descriptor => descriptor.ReducerType, descriptor => (IReducerHandler)CreateHandlerFor(descriptor))
            : _clientArtifacts.Reducers
                            .Where(IsDiscoverable)
                            .ToFrozenDictionary(
                                _ => _,
                                reducerType =>
                                {
                                    var readModelType = ResolveReadModel(reducerType);
                                    return CreateHandlerFor(reducerType, readModelType) as IReducerHandler;
                                });

        _handlersByModelType = _handlersByType.ToFrozenDictionary(
            _ => _.Value.ReadModelType,
            _ => _.Value);
        return Task.CompletedTask;
    }

    ReducerHandler CreateHandlerFor(Type reducerType, Type readModelType) =>
        CreateHandlerFor(new ReducerDescriptor(reducerType, readModelType, ReducerCatalog.IsSelfReducer(reducerType)));

    ReducerHandler CreateHandlerFor(ReducerDescriptor descriptor)
    {
        var (reducerType, readModelType, _) = descriptor;
        EventStreamReadModel.RefuseReducer(readModelType);
        EventStreamReadModel.RefuseReducer(reducerType);
        ReadModelBuilderOwnership.Validate(_eventStore, _clientArtifacts, Catalog, readModelType, reducerType, descriptor.IsSelfReducing);

        // Preserve classic metadata validation order; self inference instead needs its selected static event set.
        var sequence = descriptor.IsSelfReducing ? null : reducerType.GetEventSequenceId(_eventTypes, _eventStore.Name, readModelType);
        var invoker = ReducerInvokerSelector.Create(descriptor, _eventTypes, _artifactActivator, _namingPolicy.GetReadModelName(readModelType));
        ObserverHasOnlyGenerationHandlers.ThrowIfEmpty(reducerType, invoker.EventTypes);
        sequence ??= Registrations.RegisteredObserverMetadata.SequenceFor(reducerType, reducerType.GetCustomAttribute<ReducerAttribute>()?.EventSequenceId, _eventTypes, _eventStore.Name, () => invoker.EventTypes);
        var handler = new ReducerHandler(
            _eventStore,
            ResolveId(reducerType),
            reducerType,
            sequence,
            invoker,
            ShouldReducerBeActive(reducerType, readModelType),
            _reducerObservers);

        CancellationTokenRegistration? register = null;
        register = handler.CancellationToken.Register(() =>
        {
            lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
            {
                _handlersByType = _handlersByType.Where(_ => !ReferenceEquals(_.Value, handler)).ToFrozenDictionary();
                _handlersByModelType = _handlersByModelType.Where(_ => !ReferenceEquals(_.Value, handler)).ToFrozenDictionary();
                register?.Dispose();
            }
        });

        return handler;
    }

    Task ConnectionDisconnected()
    {
        lock (ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync))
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
        foreach (var handler in _handlersByType.Values.ToList())
        {
            handler.Disconnect();
            (handler as IDisposable)?.Dispose();
        }
    }

    void RecreateHandlersForReconnect()
    {
        var reducerTypes = _handlersByType.Values
            .Select(_ => (_.ReducerType, _.ReadModelType))
            .ToArray();

        DisconnectHandlers();

        _handlersByType = reducerTypes.ToFrozenDictionary(
            _ => _.ReducerType,
            _ => CreateHandlerFor(_.ReducerType, _.ReadModelType) as IReducerHandler);
        _handlersByModelType = _handlersByType.ToFrozenDictionary(
            _ => _.Value.ReadModelType,
            _ => _.Value);
    }

    bool IsDiscoverable(Type type)
    {
        if (!Catalog.IsDiscoverable(type))
        {
            _logger.SelfReducerNearMiss(type);
            return false;
        }

        return true;
    }

    bool ValidateWhenDispatchable(IReducerHandler handler)
    {
        if (handler.EventTypes.Any())
        {
            ValidateForOpen(handler);
            return true;
        }

        _logger.ReducerHasNoDispatchableMethods(
            handler.ReducerType,
            SkippedReducerMethods.Describe(handler.ReducerType, handler.ReadModelType, _eventTypes.AllClrTypes));
        return false;
    }

    ReducerStart StartFor(IReducerHandler handler) => _starts.GetValue(handler, static current => new(current));

    /// <summary>
    /// Refuses a reducer that resolves to HTTP delivery, which is not available yet.
    /// </summary>
    /// <param name="handler">The <see cref="IReducerHandler"/> being registered.</param>
    /// <exception cref="HttpDeliveryNotAvailable">Thrown when the reducer resolves to HTTP delivery.</exception>
    void ThrowIfDeliveredOverHttp(IReducerHandler handler)
    {
        if (Deliveries?.Resolve(handler.Id.Value, handler.ReducerType) == ObserverDelivery.Http)
        {
            throw new HttpDeliveryNotAvailable([handler.Id.Value]);
        }
    }

    void ValidateForOpen(IReducerHandler handler)
    {
        ThrowIfDeliveredOverHttp(handler);
        ClientObserverHosting.ThrowIfUnavailable(_eventStore.Connection, "Reducer", () => handler.Id.Value);
        if (GenerationDelivery == Observation.EventGenerationDelivery.Pinned)
        {
            GenerationDeliveryValidation.Validate(handler.EventTypes);
        }
    }

    async Task<ObserverStartState> StartPaced(ReducerStart start, bool initial)
    {
        var handler = start.Handler;
        var cancellationToken = start.Token;
        var sync = ReadModelBuilderOwnership.SyncFor(_eventStore, ReadModelOwnershipSync);
        using var startCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, ClientLifetime);
        ObserverStartLease? lease = null;
        try
        {
            if (!initial && !ValidateReconnect(sync, start))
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

            lock (sync)
            {
                if (!CanReconnect(handler, cancellationToken))
                {
                    lease?.Return();
                    return ObserverStartState.Pending;
                }

                RegisterReducer(handler, services, lease, cancellationToken);
                return start.State = ObserverStartState.Opened;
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
            if (RecordOpenFailure(sync, start, initial, ex) is { } outcome)
            {
                return outcome;
            }

            throw;
        }
    }

    bool ValidateReconnect(object sync, ReducerStart start)
    {
        lock (sync)
        {
            if (!CanReconnect(start.Handler, start.Token))
            {
                return false;
            }

            ValidateForOpen(start.Handler);
            return true;
        }
    }

    ObserverStartState? RecordOpenFailure(object sync, ReducerStart start, bool initial, Exception exception)
    {
        lock (sync)
        {
            if (!CanReconnect(start.Handler, start.Token))
            {
                return ObserverStartState.Pending;
            }

            if (initial && StartPacer is not null && ObserverSubscriptionStart.IsTransient(exception))
            {
                _logger.ReducerReconnectFailed(start.Handler.Id, exception);
                start.State = ObserverStartState.Supervised;
                _ = ScheduleReconnectWork(() => ReconnectUntilRegistered(start, BackoffFor(start.Handler)));
                return ObserverStartState.Supervised;
            }

            start.State = initial ? ObserverStartState.Pending : ObserverStartState.Supervised;
            return null;
        }
    }

    bool IsEnded(CancellationToken handlerToken) => handlerToken.IsCancellationRequested || ClientLifetime.IsCancellationRequested || DeliveryShutdown?.Stopping.IsCancellationRequested == true;

    bool CanReconnect(IReducerHandler handler, CancellationToken cancellationToken) =>
        !_released && !IsEnded(cancellationToken) && IsCurrent(handler);

    bool IsCurrent(IReducerHandler handler) =>
        (_handlersByType.TryGetValue(handler.ReducerType, out var current) || _handlersByModelType.TryGetValue(handler.ReadModelType, out current)) &&
        ReferenceEquals(current, handler);

    ObservationReconnectBackoff BackoffFor(IReducerHandler handler) =>
        _reconnectBackoffs.GetValue(handler, _ => new(ReconnectDelay, MaxReconnectDelay, HealthyStreamDuration, TimeProvider.System, ReconnectJitter));

    void RegisterReducer(IReducerHandler handler, IServices services, ObserverStartLease? lease, CancellationToken cancellationToken)
    {
        _logger.RegisterReducer(
            handler.Id,
            handler.EventSequenceId);

        var registration = CreateRegistration(handler);
        ConnectionId connectionId = registration.ConnectionId;
        var stream = Interlocked.Increment(ref _lastStream);

#pragma warning disable CA2000 // Dispose objects before losing scope
        var messages = new SerializedMessages<ReducerMessage>(new(new(registration)));
#pragma warning restore CA2000 // Dispose objects before losing scope

#pragma warning disable CA2000 // Dispose objects before losing scope
        var scheduler = new PartitionedDeliveryScheduler(MaxConcurrentPartitions, MaxPendingDeliveries, TimeProvider.System);
#pragma warning restore CA2000 // Dispose objects before losing scope
        var backoff = BackoffFor(handler);
        backoff.StreamOpened();
        using var start = new ObserverSubscriptionStart(lease, messages, scheduler);
        var operationsToObserve = services.Reducers.Observe(messages.Messages, cancellationToken);

        void ScheduleReconnect() => ScheduleReducerReconnect(StartFor(handler), scheduler, backoff);

        // Set by the stream itself and not by the scheduler, which already stops while the stream can still be open.
        // Set before the end is handled below, because the client can stop meanwhile. Finally covers a disposed subscription.
        var streamHasEnded = false;

        // https://github.com/dotnet/reactive/issues/459
        var subscription = operationsToObserve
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
                Task Deliver() => RunDelivery(Dispatch, cancellationToken);

                async Task Dispatch(CancellationToken deliveryToken)
                {
                    await ObserverMethod(messages, handler, events, stream, deliveryToken);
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
                    if (IsEnded(cancellationToken))
                    {
                        return Task.CompletedTask;
                    }

                    _logger.ReducerDeliveryRejected(handler.Id, partition ?? events.Partition ?? string.Empty, rejection);
                    _dispatcher.Reject(handler, events, rejection, result => messages.Publish(new(new(result)), () => !IsEnded(cancellationToken)), stream);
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
                    messages.Dispose();

                    if (!TryHandleCancelledStream(handler, scheduler, ex, cancellationToken))
                    {
                        HandleStreamError(handler, scheduler, connectionId, ex, ScheduleReconnect);
                    }
                },
                () =>
                {
                    lease?.Release();
                    scheduler.Stop();
                    messages.Dispose();
                    _logger.ReducerStreamCompleted(handler.Id);
                    ScheduleReconnect();
                });
        start.Opened(subscription);
    }

    RegisterReducer CreateRegistration(IReducerHandler handler)
    {
        var filter = ObserverEventFilter.For(handler.ReducerType, _eventStore.EventSources);
        return new RegisterReducer
        {
            ConnectionId = _eventStore.Connection.Lifecycle.ConnectionId,
            EventStore = _eventStore.Name,
            Namespace = _eventStore.Namespace,
            PageDelivery = ObserverBatchSize.For(handler.ReducerType, handler.Invoker is IBatchReducerInvoker { HasBatchMethod: true }).ToContract(),
            StateCaching = new() { Enabled = true },
            Reducer = new ReducerDefinition
            {
                GenerationDelivery = (Contracts.Observation.EventGenerationDelivery)GenerationDelivery,
                ReducerId = handler.Id,
                EventSequenceId = handler.EventSequenceId,
                EventTypes = handler.EventTypes.Select(et => new EventTypeWithKeyExpression { EventType = et.ToContract(), Key = WellKnownExpressions.EventSourceId }).ToArray(),
                ReadModel = handler.ReadModelType.GetReadModelIdentifier(),
                IsActive = handler.IsActive,
                Tags = handler.ReducerType.GetTags().ToArray(),
                Filters = new()
                {
                    FilterTags = filter.FilterTags.ToArray(),
                    EventSourceType = filter.EventSourceType.Value,
                    EventStreamType = filter.EventStreamType.Value
                },
                Hash = GetFingerprint(handler.ReducerType)
            }
        };
    }

    void ScheduleReducerReconnect(
        ReducerStart start,
        PartitionedDeliveryScheduler scheduler,
        ObservationReconnectBackoff backoff)
    {
        // Re-establish the observation after the stream ends or fails. The kernel can end a reducer's stream without
        // an error; without re-subscribing then, the reducer silently stops observing until the whole client
        // reconnects. The reducer's or client's cancellation stops it, and the delay avoids a hot loop, backing off
        // while the stream keeps ending.
        if (IsEnded(start.Token))
        {
            _ = scheduler.DrainAndDispose();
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
                _logger.ReducerReconnectFailed(start.Handler.Id, ex);
            }

            await ReconnectUntilRegistered(start, backoff);
        });
    }

    /// <summary>
    /// Re-registers until it succeeds, is cancelled, replaced or released. A failed re-registration must not be
    /// terminal: the connection can recover while this handler stays disconnected.
    /// </summary>
    /// <param name="start">The registration to start again.</param>
    /// <param name="backoff">The <see cref="ObservationReconnectBackoff"/> that paces the attempts.</param>
    /// <returns>An awaitable task.</returns>
    async Task ReconnectUntilRegistered(ReducerStart start, ObservationReconnectBackoff backoff)
    {
        var handler = start.Handler;
        var cancellationToken = start.Token;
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

                    _logger.ReconnectingReducer(handler.Id);
                    reopened = await StartPaced(start, initial: false) == ObserverStartState.Opened;
                    return;
                }
                catch (OperationCanceledException) when (waits.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _logger.ReducerReconnectFailed(handler.Id, ex);
                    if (!CanReconnect(handler, cancellationToken))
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
                _logger.ReducersReconnected(count);
            }
        }
    }

    bool TryHandleCancelledStream(
        IReducerHandler handler,
        PartitionedDeliveryScheduler scheduler,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (!IsEnded(cancellationToken))
        {
            return false;
        }

        _logger.ReducerStreamCancelled(handler.Id, exception);
        _ = scheduler.DrainAndDispose();
        return true;
    }

    void HandleStreamError(
        IReducerHandler handler,
        PartitionedDeliveryScheduler scheduler,
        ConnectionId connectionId,
        Exception exception,
        Action scheduleReconnect)
    {
        // Any other error reconnects, whatever its kind: only the reducer's own cancellation stops it.
        // A lost kernel connection stays a Warning however long it lasts: a kernel that stays away is
        // reported at Error by the connection watchdog on every failed reconnect attempt.
        switch (exception.ClassifyStreamError())
        {
            case KernelConnectionErrorKind.Cancelled:
                _logger.ReducerStreamCancelled(handler.Id, exception);
                break;
            case KernelConnectionErrorKind.ConnectionLost:
                _logger.ReducerStreamLostConnection(handler.Id, exception);
                break;
            case KernelConnectionErrorKind.SessionLost:
            case KernelConnectionErrorKind.ConnectionRefused:
                // The stream cannot use this connection id: reconnect the whole client, which
                // re-registers every reducer with a fresh connection id.
                _logger.ReducerStreamLostConnection(handler.Id, exception);
                _ = scheduler.DrainAndDispose();
                _eventStore.Connection.ReportSessionLost(connectionId);
                return;
            case KernelConnectionErrorKind.StoreAccessRefused:
                LogStoreAccessRefusal(handler);
                break;
            default:
                _logger.ReducerStreamFailed(handler.Id, exception);
                break;
        }

        scheduleReconnect();
    }

    void LogStoreAccessRefusal(IReducerHandler handler)
    {
        if (_reconnectBackoffs.TryGetValue(handler, out var backoff) && backoff.FirstStoreAccessRefusal())
        {
            _logger.ReducerStoreAccessRefused(handler.Id, _eventStore.Name);
        }
    }

    string GetFingerprint(Type reducerType) => ReducerCatalog.IsSelfReducer(reducerType)
        ? CreateSelfFingerprint(reducerType)
        : _fingerprints.GetOrAdd(
            reducerType,
            static (type, reducers) => new Lazy<string>(() => reducers.CreateFingerprint(type)),
            this).Value;

    string CreateSelfFingerprint(Type model)
    {
        try
        {
            return SelfReducerFingerprint.Create(_eventTypes, model);
        }
        catch (Exception error)
        {
            _logger.ReducerFingerprintFailed(model, error);
            return SelfReducerFingerprint.CreateFallback(_eventTypes, model);
        }
    }

    string CreateFingerprint(Type reducerType)
    {
        try
        {
            return ReducerFingerprint.Create(reducerType);
        }
        catch (Exception exception)
        {
            _logger.ReducerFingerprintFailed(reducerType, exception);
            return ReducerFingerprint.CreateFallback(reducerType);
        }
    }

    Task ObserverMethod(SerializedMessages<ReducerMessage> messages, IReducerHandler handler, ReduceOperationMessage operation, long stream, CancellationToken cancellationToken) =>
        _dispatcher.Dispatch(handler, operation, _eventStore.Namespace, result => messages.Publish(new(new(result)), () => !IsEnded(cancellationToken)), stream, cancellationToken);

    Task TrackDelivery(DateTimeOffset? deadline, Func<Task> schedule, Func<bool> isAwaited) =>
        DeliveryShutdown is { } shutdown ? shutdown.Track(deadline, schedule, isAwaited) : schedule();

    Task RunDelivery(Func<CancellationToken, Task> dispatch, CancellationToken cancellationToken) =>
        DeliveryShutdown is { } shutdown ? shutdown.Run(dispatch, cancellationToken) : dispatch(cancellationToken);

    bool ShouldReducerBeActive(Type reducerType, Type readModelType)
    {
        var active = reducerType.GetCustomAttribute<ReducerAttribute>()?.IsActive ?? true;
        if (!active)
        {
            return false;
        }

        if (readModelType.IsPassive())
        {
            return false;
        }

        return active;
    }

    void ThrowIfTypeIsNotAReducer(Type reducerType)
    {
        if (!_handlersByType.ContainsKey(reducerType))
        {
            throw new UnknownReducerType(reducerType);
        }
    }

    sealed class ReducerStart(IReducerHandler handler)
    {
        public IReducerHandler Handler { get; } = handler;

        public CancellationToken Token { get; } = handler.CancellationToken;

        public ObserverStartState State { get; set; }
    }
}
