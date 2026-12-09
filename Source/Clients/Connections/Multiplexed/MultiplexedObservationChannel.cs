// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Multiplexed;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.Multiplexed;

/// <summary>
/// Carries the observation of every reactor and reducer of one connection over a single kernel stream.
/// </summary>
/// <remarks>
/// <para>
/// A reactor or reducer opens a stream the way it opens a per-observer call: it hands over its message observable and
/// gets the observable of what the kernel sends. The stream is a tagged slice of the shared call to the kernel, which
/// is opened when the first stream opens and closed when the last one has. Messages queued at the same time travel
/// as one write, so registering many observers at start-up, or again after a reconnect, is one write instead of one
/// call each.
/// </para>
/// <para>
/// When the shared call fails or ends, every stream on it fails or ends with it, the same way every per-observer call
/// of a lost connection does, and the next stream that opens starts a fresh shared call.
/// </para>
/// </remarks>
public sealed class MultiplexedObservationChannel
{
    readonly Lock _lock = new();
    readonly IMultiplexedObservationTransport _transport;
    readonly ILogger<MultiplexedObservationChannel> _logger;
    SharedCall? _current;
    ulong _nextStreamId;

    /// <summary>
    /// Initializes a new instance of the <see cref="MultiplexedObservationChannel"/> class.
    /// </summary>
    /// <param name="service">The <see cref="IMultiplexedObservation"/> of the kernel.</param>
    /// <param name="logger">The <see cref="ILogger"/> for logging.</param>
    public MultiplexedObservationChannel(IMultiplexedObservation service, ILogger<MultiplexedObservationChannel> logger)
        : this(new InProcessMultiplexedObservationTransport(service), logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MultiplexedObservationChannel"/> class over the given transport.
    /// </summary>
    /// <param name="transport">The transport for the shared call.</param>
    /// <param name="logger">The <see cref="ILogger"/> for logging.</param>
    internal MultiplexedObservationChannel(IMultiplexedObservationTransport transport, ILogger<MultiplexedObservationChannel> logger)
    {
        _transport = transport;
        _logger = logger;
    }

    /// <summary>
    /// Gets how long the first queued message waits for companions before a write goes out. Messages that arrive in
    /// that time share the write.
    /// </summary>
    public TimeSpan CoalesceDelay { get; init; } = TimeSpan.FromMilliseconds(10);

    /// <summary>
    /// Gets the most messages one write carries.
    /// </summary>
    public int MaxMessagesPerWrite { get; init; } = 500;

    /// <summary>Gets the lifetime that bounds admission and the shared call.</summary>
    internal CancellationToken Lifetime { get; init; }

    /// <summary>Gets the maximum number of callback deliveries queued for one stream.</summary>
    internal int MaxPendingDeliveriesPerStream { get; init; } = 1024;

    /// <summary>Gets the maximum number of messages queued to write on a shared call.</summary>
    internal int MaxPendingWrites { get; init; } = 16_384;

    /// <summary>
    /// Opens a reactor stream.
    /// </summary>
    /// <param name="messages">The messages of the reactor, the first being its registration.</param>
    /// <param name="cancellationToken">Ends the stream when cancelled.</param>
    /// <returns>An observable of what the kernel sends the reactor. The stream opens when it is subscribed to.</returns>
    public IObservable<EventsToObserve> ObserveReactor(IObservable<ReactorMessage> messages, CancellationToken cancellationToken) =>
        Open(
            MultiplexedObserverKind.Reactor,
            messages,
            (message, first) => new() { Kind = first ? MultiplexedObserverKind.Reactor : MultiplexedObserverKind.Unspecified, Reactor = message },
            server => server.Reactor,
            cancellationToken);

    /// <summary>
    /// Opens a reducer stream.
    /// </summary>
    /// <param name="messages">The messages of the reducer, the first being its registration.</param>
    /// <param name="cancellationToken">Ends the stream when cancelled.</param>
    /// <returns>An observable of what the kernel sends the reducer. The stream opens when it is subscribed to.</returns>
    public IObservable<ReduceOperationMessage> ObserveReducer(IObservable<ReducerMessage> messages, CancellationToken cancellationToken) =>
        Open(
            MultiplexedObserverKind.Reducer,
            messages,
            (message, first) => new() { Kind = first ? MultiplexedObserverKind.Reducer : MultiplexedObserverKind.Unspecified, Reducer = message },
            server => server.Reducer,
            cancellationToken);

    IObservable<TOut> Open<TIn, TOut>(
        MultiplexedObserverKind kind,
        IObservable<TIn> messages,
        Func<TIn, bool, MultiplexedStreamMessage> toStreamMessage,
        Func<MultiplexedServerMessage, TOut?> payload,
        CancellationToken cancellationToken)
        where TOut : class =>
        Observable.Create<TOut>(observer =>
        {
            var stream = new ClientStream(
                MaxPendingDeliveriesPerStream,
                observer.OnCompleted,
                observer.OnError,
                server =>
                {
                    if (payload(server) is { } value)
                    {
                        observer.OnNext(value);
                    }
                });
            SharedCall call;
            ulong streamId;
            lock (_lock)
            {
                if (Lifetime.IsCancellationRequested)
                {
                    stream.Fail(new OperationCanceledException(Lifetime));
                    return Disposable.Empty;
                }

                streamId = ++_nextStreamId;
                var existing = _current is { HasEnded: false } active ? active : null;
                call = existing ?? (_current = new SharedCall(this, _transport, _logger));
                var added = call.TryAdd(streamId, stream);
                if (!added && existing is not null)
                {
                    // The previous call can end after the check above but before the stream joins it.
                    call = _current = new SharedCall(this, _transport, _logger);
                    added = call.TryAdd(streamId, stream);
                }

                if (!added)
                {
                    _current = null;
                    stream.Fail(call.EndError ?? new RpcException(new Status(StatusCode.Unavailable, "The multiplexed observation connection ended before the stream opened.")));
                    return Disposable.Empty;
                }
            }

            _logger.OpeningStream(streamId, kind);
            var first = true;
            var closed = 0;
            void Close()
            {
                if (Interlocked.Exchange(ref closed, 1) == 0)
                {
                    call.Close(streamId);
                }
            }

            var subscription = messages.Subscribe(
                message =>
                {
                    call.Send(streamId, toStreamMessage(message, first));
                    first = false;
                },
                observer.OnError,
                Close);
            var cancellation = cancellationToken.Register(() =>
            {
                Close();
                observer.OnError(new OperationCanceledException(cancellationToken));
            });
            return Disposable.Create(() =>
            {
                cancellation.Dispose();
                subscription.Dispose();
                Close();
            });
        });

    void Release(SharedCall call)
    {
        if (ReferenceEquals(Volatile.Read(ref _current), call))
        {
            Interlocked.CompareExchange(ref _current, null, call);
        }
    }

    /// <summary>
    /// The receiving end of one stream. Everything the stream's observer is told goes through its own queue and
    /// pump, in order, so an observer that is slow to take a message holds up its own stream and no other.
    /// </summary>
    sealed class ClientStream
    {
        readonly Action _complete;
        readonly Action<Exception> _fail;
        readonly Action<MultiplexedServerMessage> _deliver;
        readonly Channel<MultiplexedServerMessage> _queue;
        readonly Lock _lock = new();
        Action? _terminal;
        volatile bool _overflowed;
        ulong _sequence;

        public ClientStream(int capacity, Action complete, Action<Exception> fail, Action<MultiplexedServerMessage> deliver)
        {
            _queue = Channel.CreateBounded<MultiplexedServerMessage>(new BoundedChannelOptions(capacity) { SingleReader = true });
            _complete = complete;
            _fail = fail;
            _deliver = deliver;
            _ = Task.Run(Pump);
        }

        public bool Accept(MultiplexedServerMessage message)
        {
            if (message.Sequence != _sequence + 1)
            {
                return false;
            }

            _sequence = message.Sequence;
            return true;
        }

        public bool Deliver(MultiplexedServerMessage message)
        {
            lock (_lock)
            {
                if (_terminal is not null || _queue.Writer.TryWrite(message))
                {
                    return true;
                }

                // Stop the pump from taking another delivery while the shared call closes the stream.
                _overflowed = true;
                return false;
            }
        }

        public void Complete() => Finish(_complete);

        public void Fail(Exception error) => Finish(() => _fail(error));

        public void Overflow(Exception error)
        {
            lock (_lock)
            {
                CompleteQueue(() => _fail(error));
            }
        }

        void Finish(Action terminal)
        {
            lock (_lock)
            {
                if (_terminal is not null || _overflowed)
                {
                    return;
                }

                CompleteQueue(terminal);
            }
        }

        void CompleteQueue(Action terminal)
        {
            _terminal = terminal;
            _queue.Writer.TryComplete();
        }

        async Task Pump()
        {
            await foreach (var message in _queue.Reader.ReadAllAsync())
            {
                if (_overflowed)
                {
                    continue;
                }

                try
                {
                    _deliver(message);
                }
                catch (Exception ex)
                {
                    if (FailCallback(ex))
                    {
                        return;
                    }
                }
            }

            _terminal?.Invoke();
        }

        bool FailCallback(Exception error)
        {
            lock (_lock)
            {
                if (_overflowed)
                {
                    // Overflow owns the terminal error even if the callback in flight threw.
                    return false;
                }

                CompleteQueue(() => _fail(error));
            }

            _fail(error);
            return true;
        }
    }

    sealed class SharedCall
    {
        readonly MultiplexedObservationChannel _channel;
        readonly ILogger<MultiplexedObservationChannel> _logger;
        readonly Lock _lock = new();
        readonly Dictionary<ulong, ClientStream> _streams = [];
        readonly Channel<MultiplexedStreamMessage> _outbound;
        readonly Action<bool>? _shutdown;
        bool _ended;
        Exception? _endError;

        public SharedCall(MultiplexedObservationChannel channel, IMultiplexedObservationTransport transport, ILogger<MultiplexedObservationChannel> logger)
        {
            _channel = channel;
            _logger = logger;
            _outbound = Channel.CreateBounded<MultiplexedStreamMessage>(new BoundedChannelOptions(channel.MaxPendingWrites) { SingleReader = true });
            try
            {
                var shutdown = transport.Open(Writes, Receive, error => End(error), channel.Lifetime);
                bool ended;
                lock (_lock)
                {
                    ended = _ended;
                    _shutdown = shutdown;
                }

                if (ended)
                {
                    shutdown(false);
                }
            }
            catch (Exception ex)
            {
                End(ex);
            }
        }

        public bool HasEnded
        {
            get
            {
                lock (_lock)
                {
                    return _ended;
                }
            }
        }

        public Exception? EndError
        {
            get
            {
                lock (_lock)
                {
                    return _endError;
                }
            }
        }

        public bool TryAdd(ulong streamId, ClientStream stream)
        {
            lock (_lock)
            {
                if (_ended)
                {
                    return false;
                }

                _streams[streamId] = stream;
                return true;
            }
        }

        public void Send(ulong streamId, MultiplexedStreamMessage message)
        {
            message.StreamId = streamId;
            EnqueueWrite(message);
        }

        public void Close(ulong streamId)
        {
            bool last;
            lock (_lock)
            {
                if (!_streams.Remove(streamId))
                {
                    return;
                }

                last = _streams.Count == 0;
            }

            EnqueueWrite(new() { StreamId = streamId, Close = true });
            if (last)
            {
                End(null, drainRequests: true);
            }
        }

        void EnqueueWrite(MultiplexedStreamMessage message)
        {
            if (!_outbound.Writer.TryWrite(message) && !HasEnded)
            {
                _logger.OutboundOverflowed(_outbound.Reader.Count);
                End(new RpcException(new Status(StatusCode.ResourceExhausted, "The multiplexed observation write queue is full.")));
            }
        }

        async IAsyncEnumerable<MultiplexedClientMessage> Writes([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var reader = _outbound.Reader;
            while (await reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                if (_channel.CoalesceDelay > TimeSpan.Zero)
                {
                    await Task.Delay(_channel.CoalesceDelay, cancellationToken).ConfigureAwait(false);
                }

                var batch = new List<MultiplexedStreamMessage>();
                while (batch.Count < _channel.MaxMessagesPerWrite && reader.TryRead(out var message))
                {
                    batch.Add(message);
                }

                if (batch.Count > 0)
                {
                    _logger.WritingMessages(batch.Count);
                    yield return new() { Messages = batch };
                }
            }
        }

        void Receive(MultiplexedServerMessage message)
        {
            ClientStream? stream;
            lock (_lock)
            {
                _streams.TryGetValue(message.StreamId, out stream);
            }

            if (stream is null)
            {
                return;
            }

            if (!stream.Accept(message))
            {
                _logger.OutOfOrderMessage(message.StreamId, message.Sequence);
                End(new InvalidOperationException($"The multiplexed observation stream {message.StreamId} delivered message {message.Sequence} out of order."));
                return;
            }

            if (message.End is null)
            {
                if (!stream.Deliver(message))
                {
                    _logger.StreamOverflowed(message.StreamId);
                    try
                    {
                        Close(message.StreamId);
                    }
                    finally
                    {
                        stream.Overflow(new RpcException(new Status(StatusCode.ResourceExhausted, "The multiplexed observation delivery queue is full.")));
                    }
                }

                return;
            }

            lock (_lock)
            {
                _streams.Remove(message.StreamId);
            }

            if (message.End.StatusCode == 0)
            {
                stream.Complete();
            }
            else
            {
                stream.Fail(new Grpc.Core.RpcException(new((Grpc.Core.StatusCode)message.End.StatusCode, message.End.Detail)));
            }
        }

        void End(Exception? error, bool drainRequests = false)
        {
            ClientStream[] streams;
            Action<bool>? shutdown;
            lock (_lock)
            {
                if (_ended)
                {
                    return;
                }

                _ended = true;
                _endError = error;
                shutdown = _shutdown;
                streams = [.. _streams.Values];
                _streams.Clear();
            }

            _channel.Release(this);
            shutdown?.Invoke(drainRequests);
            _outbound.Writer.TryComplete();
            _logger.ConnectionEnded(streams.Length, error);
            foreach (var stream in streams)
            {
                if (error is null)
                {
                    stream.Complete();
                }
                else
                {
                    stream.Fail(error);
                }
            }
        }
    }
}
