// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Threading.Channels;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Contracts.Sequences;
using Grpc.Core;
using Grpc.Net.Client;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Client;
using ProtoBuf.Grpc.Configuration;

namespace Cratis.Chronicle.Chaos;

/// <summary>Implements registration barriers, heartbeat and multiplexed delivery over one kernel channel.</summary>
internal sealed class GrpcShapeSession : IShapeSession
{
    readonly CancellationTokenSource _lifetime = new();
    readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly SemaphoreSlim _writeLock = new(1);
    readonly GrpcChannel _channel;
    readonly CancellationToken _stopping;
    readonly Task _heartbeat;
    AsyncDuplexStreamingCall<MultiplexedClientMessage, MultiplexedServerMessage>? _observers;
    Task _deliveries = Task.CompletedTask;
    ulong _streamId;

    /// <summary>Starts the connection heartbeat for the given channel.</summary>
    /// <param name="channel">The owned channel for this attempt.</param>
    /// <param name="connectionId">The process connection identifier.</param>
    internal GrpcShapeSession(GrpcChannel channel, string connectionId)
    {
        _channel = channel;
        _stopping = _lifetime.Token;
        _heartbeat = Monitor(() => KeepAlive(connectionId));
    }

    /// <inheritdoc/>
    public Task Connected => _connected.Task;

    /// <inheritdoc/>
    public Task Closed => _closed.Task;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _lifetime.CancelAsync();
        _observers?.Dispose();
        _channel.Dispose();
        await Task.WhenAll(_heartbeat, _deliveries);
        _writeLock.Dispose();
        _lifetime.Dispose();
    }

    /// <inheritdoc/>
    public async Task Apply(ShapeWave wave, ShapeSubscriber subscriber, CancellationToken cancellation)
    {
        try
        {
            var registrations = new List<MultiplexedStreamMessage>();
            foreach (var request in wave.Requests)
            {
                switch (request)
                {
                    case RegisterReactor reactor:
                        registrations.Add(new() { StreamId = ++_streamId, Kind = MultiplexedObserverKind.Reactor, Reactor = new(new(reactor)) });
                        break;
                    case RegisterReducer reducer:
                        registrations.Add(new() { StreamId = ++_streamId, Kind = MultiplexedObserverKind.Reducer, Reducer = new(new(reducer)) });
                        break;
                    default:
                        await Register(request, Context(cancellation)).WaitAsync(cancellation);
                        break;
                }
            }

            if (registrations.Count == 0) return;
            if (_observers is null)
            {
                _observers = OpenObservers(_channel.CreateCallInvoker(), _stopping);
                _deliveries = Monitor(() => Serve(subscriber));
            }
            await WriteObservers(registrations, cancellation);
        }
        catch (RpcException exception) when (Interrupted(exception))
        {
            _closed.TrySetResult();
        }
    }

    /// <inheritdoc/>
    public async Task<bool> Append(AppendRequest request, CancellationToken cancellation)
    {
        try
        {
            var reply = await Service<IEventSequences>().Append(request, Context(cancellation));
            return reply.IsSuccess && reply.Response is { IsSuccess: true };
        }
        catch (RpcException exception) when (Interrupted(exception))
        {
            return false;
        }
        catch (ObjectDisposedException) when (_stopping.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<string?> Read(GetInstanceByKeyRequest request, CancellationToken cancellation)
    {
        try
        {
            var response = await Service<IReadModels>().GetInstanceByKey(request, Context(cancellation));
            return response.ProjectedEventsCount == 0 ? response.ReadModel : null;
        }
        catch (RpcException exception) when (Interrupted(exception) || exception.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
        catch (ObjectDisposedException) when (_stopping.IsCancellationRequested)
        {
            return null;
        }
    }

    static CallContext Context(CancellationToken cancellation) => new(new CallOptions(cancellationToken: cancellation));

    static bool Interrupted(RpcException exception) => exception.StatusCode is
        StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Cancelled;

    static async Task RequireSuccess(Task<CommandResult> command)
    {
        if (!(await command).IsSuccess) throw new InvalidOperationException("A shape registration command was rejected.");
    }

    static async IAsyncEnumerable<T> Receive<T>(IObservable<T> stream, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        var incoming = Channel.CreateUnbounded<T>();
        using var subscription = stream.Subscribe(
            value => incoming.Writer.TryWrite(value),
            error => incoming.Writer.TryComplete(error),
            () => incoming.Writer.TryComplete());
        await foreach (var value in incoming.Reader.ReadAllAsync(cancellation)) yield return value;
    }

    static AsyncDuplexStreamingCall<MultiplexedClientMessage, MultiplexedServerMessage> OpenObservers(CallInvoker invoker, CancellationToken cancellation)
    {
        var contract = typeof(IMultiplexedObservation);
        var configuration = BinderConfiguration.Default;
        var binder = configuration.Binder;
        _ = binder.IsServiceContract(contract, out var service);
        _ = binder.IsOperationContract(contract.GetMethod(nameof(IMultiplexedObservation.Observe))!, out var operation);
        if (service is null || operation is null)
        {
            throw new InvalidOperationException("The multiplexed observation contract could not be bound.");
        }

        var method = new Method<MultiplexedClientMessage, MultiplexedServerMessage>(
            MethodType.DuplexStreaming,
            service,
            operation,
            configuration.GetMarshaller<MultiplexedClientMessage>(),
            configuration.GetMarshaller<MultiplexedServerMessage>());
        return invoker.AsyncDuplexStreamingCall(method, null, new(cancellationToken: cancellation));
    }

    T Service<T>()
        where T : class => _channel.CreateGrpcService<T>();

    Task Register(object request, CallContext context) => request switch
    {
        EnsureEventStoreRequest store => RequireSuccess(Service<IEventStores>().EnsureEventStore(store, context)),
        EnsureNamespaceRequest ns => RequireSuccess(Service<INamespaces>().EnsureNamespace(ns, context)),
        RegisterEventTypesRequest types => RequireSuccess(Service<IEventTypes>().RegisterEventTypes(types, context)),
        RegisterEventSourcesRequest sources => RequireSuccess(Service<IEventSources>().RegisterEventSources(sources, context)),
        _ => RegisterModels(request, context)
    };

    Task RegisterModels(object request, CallContext context) => request switch
    {
        RegisterManyRequest models => Service<IReadModels>().RegisterMany(models, context),
        RegisterConstraintsRequest constraints => Service<IConstraints>().Register(constraints),
        RegisterRequest projections => Service<IProjections>().Register(projections, context),
        _ => throw new InvalidOperationException("Unrecognized shape registration request.")
    };

    async Task KeepAlive(string connectionId)
    {
        var connections = Service<IConnectionService>();
        var request = new ConnectRequest
        {
            ConnectionId = connectionId,
            ProcessId = System.Environment.ProcessId,
            ClientType = "ChaosShapeWorker"
        };
        var stream = connections.Connect(request, Context(_stopping));
        await foreach (var ping in Receive(stream.Timeout(TimeSpan.FromSeconds(10)), _stopping))
        {
            var context = new CallContext(new CallOptions(deadline: DateTime.UtcNow.AddSeconds(3), cancellationToken: _stopping));
            await connections.ConnectionKeepAlive(new() { ConnectionId = ping.ConnectionId }, context);
            _connected.TrySetResult();
        }
    }

    async Task Serve(ShapeSubscriber subscriber)
    {
        var stream = _observers!.ResponseStream;
        while (await stream.MoveNext(_stopping))
        {
            var delivery = stream.Current;
            if (delivery.End is { } end)
            {
                if (end.StatusCode == (int)StatusCode.OK) return;
                throw new RpcException(new((StatusCode)end.StatusCode, "Shape observation ended."));
            }

            var answer = new MultiplexedStreamMessage { StreamId = delivery.StreamId };
            if (delivery.Reactor is { } reactor) answer.Reactor = new(new(await subscriber.Answer(reactor, _stopping)));
            if (delivery.Reducer is { } reducer) answer.Reducer = new(new(await subscriber.Answer(reducer, _stopping)));
            await WriteObservers([answer], _stopping);
        }
    }

    async Task WriteObservers(IList<MultiplexedStreamMessage> messages, CancellationToken cancellation)
    {
        await _writeLock.WaitAsync(cancellation);
        try
        {
            await _observers!.RequestStream.WriteAsync(new() { Messages = messages }, cancellation);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    async Task Monitor(Func<Task> stream)
    {
        try
        {
            await stream();
            _closed.TrySetResult();
        }
        catch (Exception exception) when (_stopping.IsCancellationRequested || exception is TimeoutException ||
            (exception is RpcException rpc && Interrupted(rpc)))
        {
            _closed.TrySetResult();
        }
        catch (Exception exception)
        {
            _closed.TrySetException(exception);
        }
    }
}
