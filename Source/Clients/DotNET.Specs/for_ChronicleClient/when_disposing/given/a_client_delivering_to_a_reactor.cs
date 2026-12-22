// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.for_ChronicleClient.when_reading_startup_status.given;
using Cratis.Chronicle.Reactors;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.for_ChronicleClient.when_disposing.given;

public class a_client_delivering_to_a_reactor : a_client_with_a_controlled_kernel
{
    static readonly EventType _eventType = new("orders", 1);
    readonly Subject<EventsToObserve> _observed = new();
    readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource _cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource<Exception?> _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected IEventStore _eventStore;
    protected int _deliveries;

    async Task Establish()
    {
        _services.Reactors.Observe(Arg.Any<IObservable<ReactorMessage>>(), Arg.Any<CallContext>()).Returns(_observed);
        _eventStore = await OpenConnected();
        await _eventStore.Reactors.Register("in-flight", builder => builder.WithEventType(_eventType), Handle);
    }

    void Destroy() => ReleaseHandler();

    protected async Task StartDelivery()
    {
        Deliver("first", 0);
        await _entered.Task.WaitAsync(_deadline, TimeProvider.System);
    }

    protected void Deliver(string partition, EventSequenceNumber sequenceNumber) => _observed.OnNext(new()
    {
        Partition = partition,
        Events = [new Contracts.Events.AppendedEvent
        {
            Context = (EventContext.Empty with { EventType = _eventType, SequenceNumber = sequenceNumber }).ToContract(),
            Content = "{}"
        }]
    });

    protected void ReleaseHandler() => _release.TrySetResult();

    protected virtual Task FinishHandling() => Task.CompletedTask;

    async Task Handle(ReactorEvent _, CancellationToken token)
    {
        if (Interlocked.Increment(ref _deliveries) != 1)
        {
            return;
        }

        await using var registration = token.Register(() => _cancelled.TrySetResult());
        _entered.TrySetResult();
        try
        {
            await _release.Task;
            await FinishHandling();
            token.ThrowIfCancellationRequested();
            _exited.TrySetResult(null);
        }
        catch (Exception exception)
        {
            _exited.TrySetResult(exception);
            throw;
        }
    }
}
