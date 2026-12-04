// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;
using ContractReducers = Cratis.Chronicle.Contracts.Observation.Reducers.IReducers;

namespace Cratis.Chronicle.Reducers.for_Reducers.given;

public class a_reducer_reconnecting_asynchronously : a_reducer_whose_stream_completes
{
    protected static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    protected readonly List<TimeSpan> _delays = [];
    protected readonly TaskCompletionSource<IServices> _connectionEstablished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly IServices _reconnectedServices = Substitute.For<IServices>();
    protected readonly ContractReducers _reconnectedReducers = Substitute.For<ContractReducers>();
    Task<Task>? _invocation;

    protected override TimeSpan ReconnectDelay => TimeSpan.FromMilliseconds(10);

    protected override Func<double> ReconnectJitter => () => 1;

    protected override Func<TimeSpan, CancellationToken, Task> WaitBeforeReconnect => (delay, _) =>
    {
        _delays.Add(delay);
        return Task.CompletedTask;
    };

    protected int ReconnectedRegistrations => _reconnectedReducers.ReceivedCalls().Count();

    async Task Establish()
    {
        _reducers.Release();
        var lifecycle = _eventStore.Connection.Lifecycle;
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor, IGetServicesAsynchronously>();
        _servicesAccessor = (IChronicleServicesAccessor)connection;
        _servicesAccessor.Services.Returns(_services);
        connection.Lifecycle.Returns(lifecycle);
        _eventStore.Connection.Returns(connection);
        _reconnectedServices.Reducers.Returns(_reconnectedReducers);
        _reconnectedReducers.Observe(Arg.Any<IObservable<ReducerMessage>>(), Arg.Any<CallContext>())
            .Returns(Observable.Never<ReduceOperationMessage>());
#pragma warning disable CA2012 // Configuring a substitute, not consuming the ValueTask.
        ((IGetServicesAsynchronously)connection).GetServices(Arg.Any<CancellationToken>())
            .Returns(call => GetServices(call.Arg<CancellationToken>()));
#pragma warning restore CA2012
        _reducers = CreateReducers();
        await _reducers.Register();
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
        _reducers.Release();
    }
}
