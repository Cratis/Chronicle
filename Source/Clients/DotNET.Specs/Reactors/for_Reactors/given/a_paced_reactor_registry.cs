// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Reactive.Linq;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.for_ObserverStartPacer.given;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Reactors.for_Reactors.given;

public class a_paced_reactor_registry : all_dependencies
{
    protected static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    protected static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1);
    protected readonly StartClock _clock = new();
    int _reactorSubscriptions;

    protected virtual int Slots => 2;

    protected int ReactorSubscriptions => Volatile.Read(ref _reactorSubscriptions);

    protected override IChronicleConnection CreateConnection()
    {
        var connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor, IGetServicesAsynchronously>();
#pragma warning disable CA2012 // Configuring a substitute, not consuming the ValueTask.
        ((IGetServicesAsynchronously)connection).GetServices(Arg.Any<CancellationToken>())
            .Returns(call => ResolveServices(call.Arg<CancellationToken>()));
#pragma warning restore CA2012
        return connection;
    }

    private protected override ObserverStartPacer CreateStartPacer(IChronicleConnection connection) => ObserverStartPacer.For(
        connection, new() { MaxConcurrentStarts = Slots, StartSettleTime = SettleTime, MaxStartJitter = TimeSpan.Zero }, _clock, () => 0);

    protected virtual ValueTask<IServices> ResolveServices(CancellationToken cancellationToken) => ValueTask.FromResult(_services);

    protected virtual IObservable<EventsToObserve> Observe() => Observable.Create<EventsToObserve>(_ =>
    {
        Interlocked.Increment(ref _reactorSubscriptions);
        return Disposable.Empty;
    });

    void Establish()
    {
        _eventStore.EventTypes.Returns(_eventTypes);
        var eventTypes = new EventTypesForSpecifications([typeof(Started)]);
        _eventTypes.AllClrTypes.Returns(eventTypes.AllClrTypes);
        _eventTypes.GetEventTypeFor(Arg.Any<Type>()).Returns(call => eventTypes.GetEventTypeFor(call.Arg<Type>()));
        _services.Reactors.Observe(Arg.Any<IObservable<ReactorMessage>>(), Arg.Any<CallContext>()).Returns(_ => Observe());
    }

    void Destroy() => _reactors.Release();

    [EventType]
    public record Started;
}
