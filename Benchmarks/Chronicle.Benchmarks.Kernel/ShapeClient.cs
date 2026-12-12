// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;
using ProtoBuf.Grpc;
using ProtoBuf.Meta;

namespace Cratis.Chronicle.Benchmarks.Kernel;

/// <summary>
/// Runs one shape session through the in-process contract services, keeping its observation streams open until disposal.
/// </summary>
/// <param name="services">The in-process contract services.</param>
/// <param name="session">The registration waves for the namespace.</param>
/// <param name="subscriber">The delivery responder shared by all shape clients.</param>
/// <param name="recordFault">Records the namespace, stream and error of an unexpected stream failure.</param>
internal sealed class ShapeClient(IServices services, ShapeSession session, ShapeSubscriber subscriber, Action<string> recordFault) : IAsyncDisposable
{
    readonly CancellationTokenSource _cancellation = new();
    readonly CompositeDisposable _subscriptions = new();
    readonly CompositeDisposable _answerSubjects = new();

    CallContext Context => _cancellation.Token;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _cancellation.CancelAsync();
        _subscriptions.Dispose();
        _answerSubjects.Dispose();
        _cancellation.Dispose();
    }

    /// <summary>
    /// Claims the connection, then submits the ordered registration waves.
    /// </summary>
    /// <returns>A task that completes when the requests have been sent and the streams opened.</returns>
    internal async Task Run()
    {
        await Connect();
        foreach (var wave in session.Waves)
        {
            await Task.WhenAll(wave.Requests.Select(Send));
        }
    }

    async Task Connect()
    {
        var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new ConnectRequest
        {
            ConnectionId = session.ConnectionId,
            ClientType = "shape",
            ClientVersion = "shape",
            ProcessId = Environment.ProcessId,
            ProcessPath = "shape",
            MachineName = Environment.MachineName,
        };
        var faulted = 0;
        void ConnectionFailed(string error)
        {
            if (Interlocked.Exchange(ref faulted, 1) == 0)
            {
                RecordFault($"connection {session.ConnectionId}", error);
                connected.TrySetException(new InvalidOperationException(error));
            }
        }

        _subscriptions.Add(services.Connections.Connect(request, Context).Subscribe(
            keepAlive =>
            {
                connected.TrySetResult();
                _ = AnswerKeepAlive(keepAlive, ConnectionFailed);
            },
            error => ConnectionFailed(error.Message),
            () => ConnectionFailed("Stream completed unexpectedly.")));
        await connected.Task.WaitAsync(TimeSpan.FromSeconds(30), _cancellation.Token);
    }

    async Task AnswerKeepAlive(ConnectionKeepAlive keepAlive, Action<string> connectionFailed)
    {
        try
        {
            await services.Connections.ConnectionKeepAlive(keepAlive, Context);
        }
        catch (Exception error)
        {
            connectionFailed(error.Message);
        }
    }

    Task Send(object request) => RuntimeTypeModel.Default.DeepClone(request) switch
    {
        EnsureEventStoreRequest command => services.EventStores.EnsureEventStore(command, Context).EnsureSuccess(),
        EnsureNamespaceRequest command => services.Namespaces.EnsureNamespace(command, Context).EnsureSuccess(),
        RegisterEventTypesRequest command => services.EventTypes.RegisterEventTypes(command, Context).EnsureSuccess(),
        RegisterEventSourcesRequest command => services.EventSources.RegisterEventSources(command, Context).EnsureSuccess(),
        RegisterManyRequest command => services.ReadModels.RegisterMany(command, Context),
        RegisterConstraintsRequest command => services.Constraints.Register(command),
        RegisterRequest command => services.Projections.Register(command, Context),
        RegisterReactor command => Observe(command),
        RegisterReducer command => Observe(command),
        _ => throw new InvalidOperationException($"Unsupported shape request: {request.GetType().FullName}."),
    };

    Task Observe(RegisterReactor registration)
    {
        var id = registration.Reactor.ReactorId;
        var token = _cancellation.Token;
        var answers = CreateAnswers<ReactorMessage>();
        _subscriptions.Add(services.Reactors.Observe(answers.StartWith(new ReactorMessage(new(registration))), token)
            .Where(delivery => delivery.DeliveryId != 0 && delivery.ReplayState == ReplayState.None)
            .SelectMany(delivery => Observable.FromAsync(() => subscriber.Answer(delivery, token)))
            .Subscribe(
                result => answers.OnNext(new ReactorMessage(new(result))),
                error => RecordFault(id, error.Message),
                () => RecordFault(id, "Stream completed unexpectedly.")));

        return Task.CompletedTask;
    }

    Task Observe(RegisterReducer registration)
    {
        var id = registration.Reducer.ReducerId;
        var token = _cancellation.Token;
        var answers = CreateAnswers<ReducerMessage>();
        _subscriptions.Add(services.Reducers.Observe(answers.StartWith(new ReducerMessage(new(registration))), token)
            .Where(delivery => delivery.DeliveryId != 0 && delivery.ReplayState == ReplayState.None)
            .SelectMany(delivery => Observable.FromAsync(() => subscriber.Answer(delivery, token)))
            .Subscribe(
                result => answers.OnNext(new ReducerMessage(new(result))),
                error => RecordFault(id, error.Message),
                () => RecordFault(id, "Stream completed unexpectedly.")));

        return Task.CompletedTask;
    }

    ISubject<TMessage, TMessage> CreateAnswers<TMessage>()
    {
        var subject = new Subject<TMessage>();
        _answerSubjects.Add(subject);
        return Subject.Synchronize(subject);
    }

    void RecordFault(string stream, string error)
    {
        if (!_cancellation.IsCancellationRequested)
        {
            recordFault($"{session.Namespace}/{stream}: {error}");
        }
    }
}
