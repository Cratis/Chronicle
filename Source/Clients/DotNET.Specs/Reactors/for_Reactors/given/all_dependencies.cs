// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Traces;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

using ContractObservers = Cratis.Chronicle.Contracts.Observation.IObservers;
using ContractReactors = Cratis.Chronicle.Contracts.Observation.Reactors.IReactors;

namespace Cratis.Chronicle.Reactors.for_Reactors.given;

public class all_dependencies : Specification
{
    protected readonly CancellationTokenSource _clientLifetime = new();
    protected IEventStore _eventStore;
    protected IEventTypes _eventTypes;
    protected IClientArtifactsProvider _clientArtifactsProvider;
    protected IServiceProvider _serviceProvider;
    protected IClientArtifactsActivator _artifactActivator;
    protected IActivateReactorMiddlewares _middlewaresActivator;
    protected IReactorMiddlewares _middlewares;
    protected IEventSerializer _eventSerializer;
    protected ICausationManager _causationManager;
    protected IActivitySource<Reactors> _activitySource;
    System.Diagnostics.ActivitySource _traceSource;
    protected IReactorSideEffectHandlers _sideEffectHandlers;
    protected IReactorContextValuesBuilder _reactorContextValuesBuilder;
    protected ILogger<Reactors> _logger;
    protected ILoggerFactory _loggerFactory;
    protected IChronicleServicesAccessor _servicesAccessor;
    protected IServices _services;
    protected ContractObservers _observers;
    protected IConnectionLifecycle _connectionLifecycle;
    protected IIdentityProvider _identityProvider;
    protected Reactors _reactors;

    protected virtual Observation.EventGenerationDelivery GenerationDelivery => Observation.EventGenerationDelivery.Compatibility;

    protected virtual int MaxConcurrentPartitions => Observation.PartitionedDeliveryScheduler.DefaultMaxConcurrentPartitions;

    protected virtual TimeSpan ReconnectDelay => TimeSpan.FromSeconds(2);

    private protected virtual ReactorDeliveryShutdown? DeliveryShutdown => null;

    protected virtual Func<double> ReconnectJitter => Random.Shared.NextDouble;

    protected virtual Func<TimeSpan, CancellationToken, Task> WaitBeforeReconnect => WaitOnAStoppedClock;

    protected virtual Func<Func<Task>, Task> ScheduleReconnectWork => work => Task.Run(work);

    /// <summary>
    /// Waits as if no time passes in a specification: a zero wait is over at once, and any other wait ends only
    /// when it is cancelled - a fact the specification controls - instead of on the wall clock.
    /// </summary>
    /// <param name="wait">The wait the reconnect asked for.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> that ends the wait.</param>
    /// <returns>A <see cref="Task"/> that completes at once for a zero wait, and is cancelled otherwise.</returns>
    static Task WaitOnAStoppedClock(TimeSpan wait, CancellationToken cancellationToken)
    {
        if (wait == TimeSpan.Zero)
        {
            return Task.CompletedTask;
        }

        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        cancellationToken.Register(() => cancelled.TrySetCanceled(cancellationToken));
        return cancelled.Task;
    }

    void Establish()
    {
        _eventStore = Substitute.For<IEventStore>();
        _eventStore.Name.Returns((EventStoreName)"test-event-store");
        _eventStore.Namespace.Returns((EventStoreNamespaceName)"test-namespace");

        _eventTypes = Substitute.For<IEventTypes>();
        _clientArtifactsProvider = Substitute.For<IClientArtifactsProvider>();
        _serviceProvider = Substitute.For<IServiceProvider>();
        _artifactActivator = Substitute.For<IClientArtifactsActivator>();
        _middlewaresActivator = Substitute.For<IActivateReactorMiddlewares>();
        _middlewares = Substitute.For<IReactorMiddlewares>();
        _middlewaresActivator.Activate(Arg.Any<IServiceProvider>()).Returns(_middlewares);
        _eventSerializer = Substitute.For<IEventSerializer>();
        _causationManager = CreateCausationManager();
        _traceSource = new System.Diagnostics.ActivitySource("reactor-specification");
        _activitySource = new Cratis.Traces.ActivitySource<Reactors>(_traceSource);
        _sideEffectHandlers = Substitute.For<IReactorSideEffectHandlers>();
        _reactorContextValuesBuilder = Substitute.For<IReactorContextValuesBuilder>();
        _logger = CreateLogger();
        _loggerFactory = Substitute.For<ILoggerFactory>();

        _connectionLifecycle = Substitute.For<IConnectionLifecycle>();
        _connectionLifecycle.ConnectionId.Returns((ConnectionId)"test-connection-id");
        _observers = Substitute.For<ContractObservers>();
        _services = Substitute.For<IServices>();
        _services.Observers.Returns(_observers);
        var contractReactors = Substitute.For<ContractReactors>();
        _services.Reactors.Returns(contractReactors);
        contractReactors.Observe(Arg.Any<IObservable<ReactorMessage>>(), Arg.Any<CallContext>())
            .Returns(Observable.Never<EventsToObserve>());

        var connection = CreateConnection();
        _servicesAccessor = connection as IChronicleServicesAccessor;
        _servicesAccessor.Services.Returns(_services);
        _eventStore.Connection.Returns(connection);
        connection.Lifecycle.Returns(_connectionLifecycle);
        _eventStore.Connection.Returns(connection);

        _identityProvider = Substitute.For<IIdentityProvider>();

        _clientArtifactsProvider.Reactors.Returns([]);

        _reactors = new Reactors(
            _eventStore,
            _eventTypes,
            _clientArtifactsProvider,
            _serviceProvider,
            _artifactActivator,
            _middlewaresActivator,
            _eventSerializer,
            _causationManager,
            _identityProvider,
            _activitySource,
            _sideEffectHandlers,
            _reactorContextValuesBuilder,
            new ReactorMethodArgumentsResolver(),
            _logger,
            _loggerFactory)
        {
            StartPacer = CreateStartPacer(connection),
            ClientLifetime = _clientLifetime.Token,
            DeliveryShutdown = DeliveryShutdown,
            GenerationDelivery = GenerationDelivery,
            MaxConcurrentPartitions = MaxConcurrentPartitions,
            ReconnectDelay = ReconnectDelay,
            ReconnectJitter = ReconnectJitter,
            WaitBeforeReconnect = WaitBeforeReconnect,
            ScheduleReconnectWork = ScheduleReconnectWork
        };
    }

    protected virtual IChronicleConnection CreateConnection() => Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();

    private protected virtual ObserverStartPacer? CreateStartPacer(IChronicleConnection connection) => null;

    protected virtual ICausationManager CreateCausationManager() => Substitute.For<ICausationManager>();

    protected virtual ILogger<Reactors> CreateLogger() => Substitute.For<ILogger<Reactors>>();

    void Destroy()
    {
        _clientLifetime.Dispose();
        _traceSource.Dispose();
    }
}
