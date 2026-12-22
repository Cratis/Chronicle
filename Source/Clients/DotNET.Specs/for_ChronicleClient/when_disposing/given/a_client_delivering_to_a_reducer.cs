// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Subjects;
using System.Text.Json;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status.given;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reducers;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_ChronicleClient.when_disposing.given;

public class a_client_delivering_to_a_reducer : a_client_with_a_controlled_kernel
{
    /// <summary>Reducer types are activated through DI and cannot reach spec fields, so the gate travels in the event content.</summary>
    static readonly ConcurrentDictionary<Guid, Gate> _gates = new();
    static readonly EventType _eventType = new("drain-reducer-event", 1);
    readonly Guid _gateId = Guid.NewGuid();
    readonly Subject<ReduceOperationMessage> _observed = new();
    readonly TaskCompletionSource<ReducerResult> _reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly Gate _gate = new();
    protected readonly ConcurrentQueue<ReducerMessage> _sent = [];
    protected IEventStore _eventStore;

    protected int Deliveries => _gate.Deliveries;

    async Task Establish()
    {
        _gates[_gateId] = _gate;
        _artifacts.EventTypes.Returns([typeof(DrainEvent)]);
        _services.Reducers.Observe(Arg.Any<IObservable<ReducerMessage>>(), Arg.Any<CallContext>()).Returns(call =>
        {
            call.Arg<IObservable<ReducerMessage>>().Subscribe(message =>
            {
                _sent.Enqueue(message);
                if (message.Content.Value is ReducerResult result)
                {
                    _reply.TrySetResult(result);
                }
            });
            return _observed;
        });
        _eventStore = await OpenConnected();
        await _eventStore.Reducers.Register<DrainingReducer, DrainModel>();
    }

    void Destroy()
    {
        ReleaseHandler();
        _gates.TryRemove(_gateId, out _);
    }

    protected async Task StartDelivery()
    {
        Deliver("first", 0);
        var first = await Task.WhenAny(_gate.Entered.Task, _reply.Task).WaitAsync(_deadline, TimeProvider.System);
        if (first == _reply.Task)
        {
            var reply = await _reply.Task;
            throw new InvalidOperationException($"The reducer replied before entering the gate: {reply.State}; {string.Join(Environment.NewLine, reply.ExceptionMessages)}");
        }
    }

    protected void Deliver(string partition, EventSequenceNumber sequenceNumber) => _observed.OnNext(new()
    {
        Partition = partition,
        DeliveryId = sequenceNumber.Value + 1,
        Events = [new Contracts.Events.AppendedEvent
        {
            Context = (EventContext.Empty with { EventType = _eventType, SequenceNumber = sequenceNumber }).ToContract(),
            Content = JsonSerializer.Serialize(new DrainEvent(_gateId), _client.Options.JsonSerializerOptions),
            GenerationalContent = new Dictionary<int, string>()
        }]
    });

    protected void ReleaseHandler() => _gate.Release.TrySetResult();

    protected bool HasPublishedResult() => _sent.Any(_ => _.Content.Value is ReducerResult);

    [EventType("drain-reducer-event")]
    public record DrainEvent(Guid Gate);

    public record DrainModel(int Count);

    public class Gate
    {
        int _deliveries;

        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Exception?> Exited { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Deliveries => Volatile.Read(ref _deliveries);

        public int Enter() => Interlocked.Increment(ref _deliveries);
    }

    public class DrainingReducer : IReducerFor<DrainModel>
    {
        [Observes<DrainEvent>]
        public async Task<DrainModel?> Reduce(EventBatch events, DrainModel? current, BatchContext context)
        {
            var gate = _gates[((DrainEvent)events.Single().Event).Gate];
            if (gate.Enter() != 1)
            {
                return current;
            }

            await using var registration = context.CancellationToken.Register(() => gate.Cancelled.TrySetResult());
            gate.Entered.TrySetResult();
            try
            {
                await gate.Release.Task;
                context.CancellationToken.ThrowIfCancellationRequested();
                gate.Exited.TrySetResult(null);
                return current;
            }
            catch (Exception exception)
            {
                gate.Exited.TrySetResult(exception);
                throw;
            }
        }
    }
}
