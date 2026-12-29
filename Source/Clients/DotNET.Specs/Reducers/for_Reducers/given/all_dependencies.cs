// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Identities;
using Cratis.Serialization;
using Cratis.Traces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Reducers.for_Reducers.given;

public class all_dependencies : Specification
{
    protected readonly CancellationTokenSource _clientLifetime = new();
    protected IEventStore _eventStore;
    protected IClientArtifactsProvider _clientArtifacts;
    protected IServiceProvider _serviceProvider;
    protected IClientArtifactsActivator _artifactActivator;
    protected IReducerValidator _reducerValidator;
    protected IEventTypes _eventTypes;
    protected IEventSerializer _eventSerializer;
    protected INamingPolicy _namingPolicy;
    protected JsonSerializerOptions _jsonSerializerOptions;
    protected IActivitySource<Reducers> _activitySource;
    protected ILogger<Reducers> _logger;
    protected IChronicleServicesAccessor _servicesAccessor;
    protected IServices _services;
    protected IObservers _observers;
    protected IIdentityProvider _identityProvider;
    protected IReducerObservers _reducerObservers;
    protected Dictionary<Type, IReducerHandler> _handlersByType;
    protected Dictionary<Type, IReducerHandler> _handlersByModelType;
    protected Reducers _reducers;

    protected virtual Observation.EventGenerationDelivery GenerationDelivery => Observation.EventGenerationDelivery.Compatibility;

    protected virtual int MaxConcurrentPartitions => Observation.PartitionedDeliveryScheduler.DefaultMaxConcurrentPartitions;

    protected virtual TimeSpan ReconnectDelay => TimeSpan.FromSeconds(2);

    private protected virtual Reactors.ReactorDeliveryShutdown? DeliveryShutdown => null;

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

        _clientArtifacts = Substitute.For<IClientArtifactsProvider>();
        _serviceProvider = Substitute.For<IServiceProvider>();
        _artifactActivator = Substitute.For<IClientArtifactsActivator>();
        _reducerValidator = Substitute.For<IReducerValidator>();
        _eventTypes = Substitute.For<IEventTypes>();
        _eventSerializer = Substitute.For<IEventSerializer>();
        _namingPolicy = new DefaultNamingPolicy();
        _jsonSerializerOptions = new();
        _activitySource = Substitute.For<IActivitySource<Reducers>>();
        _logger = Substitute.For<ILogger<Reducers>>();

        _observers = Substitute.For<IObservers>();
        _services = Substitute.For<IServices>();
        _services.Observers.Returns(_observers);

        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        _servicesAccessor = connection as IChronicleServicesAccessor;
        _servicesAccessor.Services.Returns(_services);
        _eventStore.Connection.Returns(connection);

        _handlersByType = new Dictionary<Type, IReducerHandler>();
        _handlersByModelType = new Dictionary<Type, IReducerHandler>();

        _identityProvider = Substitute.For<IIdentityProvider>();
        _reducerObservers = Substitute.For<IReducerObservers>();

        _reducers = CreateReducers();
    }

    void Destroy() => _clientLifetime.Dispose();

    protected Reducers CreateReducers()
    {
        var reducers = new Reducers(
            _eventStore,
            _clientArtifacts,
            _serviceProvider,
            _artifactActivator,
            _reducerValidator,
            _eventTypes,
            _namingPolicy,
            _jsonSerializerOptions,
            _identityProvider,
            _reducerObservers,
            _activitySource,
            _logger)
        {
            ClientLifetime = _clientLifetime.Token,
            DeliveryShutdown = DeliveryShutdown,
            GenerationDelivery = GenerationDelivery,
            MaxConcurrentPartitions = MaxConcurrentPartitions,
            ReconnectDelay = ReconnectDelay,
            ReconnectJitter = ReconnectJitter,
            WaitBeforeReconnect = WaitBeforeReconnect,
            ScheduleReconnectWork = ScheduleReconnectWork
        };

        // Use reflection to set the private handler fields
        var handlersByTypeField = typeof(Reducers).GetField("_handlersByType", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        handlersByTypeField?.SetValue(reducers, _handlersByType);

        var handlersByModelTypeField = typeof(Reducers).GetField("_handlersByModelType", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        handlersByModelTypeField?.SetValue(reducers, _handlersByModelType);
        return reducers;
    }
}
