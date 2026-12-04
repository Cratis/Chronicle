// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;
using ContractReactors = Cratis.Chronicle.Contracts.Observation.Reactors.IReactors;

namespace Cratis.Chronicle.Reactors.for_Reactors.given;

public class a_reactor_reconnecting_asynchronously : a_reactor_whose_stream_completes
{
    protected static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    protected readonly List<TimeSpan> _delays = [];
    protected readonly TaskCompletionSource<IServices> _connectionEstablished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly IServices _reconnectedServices = Substitute.For<IServices>();
    protected readonly ContractReactors _reconnectedReactors = Substitute.For<ContractReactors>();
    Task<Task>? _invocation;

    protected override TimeSpan ReconnectDelay => TimeSpan.FromMilliseconds(10);

    protected override Func<double> ReconnectJitter => () => 1;

    protected override Func<TimeSpan, CancellationToken, Task> WaitBeforeReconnect => (delay, _) =>
    {
        _delays.Add(delay);
        return Task.CompletedTask;
    };

    protected int ReconnectedRegistrations => _reconnectedReactors.ReceivedCalls().Count();

    protected override void ConfigureConnection()
    {
        _reactors.Release();
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor, IGetServicesAsynchronously>();
        _servicesAccessor = (IChronicleServicesAccessor)connection;
        _servicesAccessor.Services.Returns(_services);
        connection.Lifecycle.Returns(_connectionLifecycle);
        _eventStore.Connection.Returns(connection);
        _reconnectedServices.Reactors.Returns(_reconnectedReactors);
        _reconnectedReactors.Observe(Arg.Any<IObservable<ReactorMessage>>(), Arg.Any<CallContext>())
            .Returns(Observable.Never<EventsToObserve>());
#pragma warning disable CA2012 // Configuring a substitute, not consuming the ValueTask.
        ((IGetServicesAsynchronously)connection).GetServices(Arg.Any<CancellationToken>())
            .Returns(call => GetServices(call.Arg<CancellationToken>()));
#pragma warning restore CA2012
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
            ReconnectDelay = ReconnectDelay,
            ReconnectJitter = ReconnectJitter,
            WaitBeforeReconnect = WaitBeforeReconnect,
            ScheduleReconnectWork = ScheduleReconnectWork
        };
    }

    protected virtual ValueTask<IServices> GetServices(CancellationToken cancellationToken) =>
        new(_connectionEstablished.Task.WaitAsync(cancellationToken));

    protected async Task<Task> StartReconnect()
    {
        _servicesAccessor.ClearReceivedCalls();
        EndTheFirstStream();

        // Observe the invocation returning an incomplete task, even if a regression blocks the work itself.
        _invocation = Task.Factory.StartNew(_reconnectWork.Single(), CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default);
        return await _invocation.WaitAsync(Deadline);
    }

    protected bool LoggedConnectFailure(Exception failure) => _logger.ReceivedCalls().Any(call =>
        call.GetMethodInfo().Name == nameof(ILogger.Log) && call.GetArguments() is [LogLevel.Error, _, _, Exception error, _] && error == failure);

    async Task Destroy()
    {
        _connectionEstablished.TrySetResult(_reconnectedServices);
        if (_invocation is not null)
        {
            await _invocation.Unwrap().WaitAsync(Deadline);
        }
        _reactors.Release();
        _firstStream.Dispose();
    }
}
