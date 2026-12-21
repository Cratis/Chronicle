// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_live_delivery_does_not_answer.given;

/// <summary>
/// A client reactor observer whose client does not answer a live delivery within the live subscriber timeout,
/// the way a handler paused on a breakpoint does not.
/// </summary>
public class a_client_observer_with_an_unanswered_live_delivery : for_Observer.given.an_observer_that_lost_its_client
{
    protected static readonly Key Partition = "paused-partition";
    protected static readonly EventSequenceNumber DeliveredEvent = 42UL;
    protected static readonly SiloAddress ClientSilo = SiloAddress.FromParsableString("127.0.0.1:11111@1");
    protected readonly TaskCompletionSource<ObserverSubscriberResult> _unanswered = new();
    protected IReactorObserverSubscriber _reactor;
    protected IConnectedClients _connectedClients;

    protected virtual bool RunsWithDebugger => false;

    protected override Observers CreateObserversConfig() => new() { SubscriberTimeout = 1, WriteCoalescingInterval = 0 };

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        silo.AddProbe(_ => _connectedClients);
        silo.AddProbe(_ => _reactor);
    }

    async Task Establish()
    {
        _client = _client with { IsRunningWithDebugger = RunsWithDebugger };
        _connectedClients = Substitute.For<IConnectedClients>();
        _connectedClients.IsConnected(Arg.Any<ConnectionId>()).Returns(true);
        _connectedClients.GetConnectedClient(Arg.Any<ConnectionId>()).Returns(_client);
        _reactor = Substitute.For<IReactorObserverSubscriber>();
        _reactor.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(_unanswered.Task);
        _jobsManager
            .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _eventSequence.GetTailSequenceNumber().Returns(EventSequenceNumber.Unavailable);
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], ClientSilo, _client);
        await _silo.TimerRegistry.FireAllAsync();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = DeliveredEvent, LastHandledEventSequenceNumber = 41UL };
    }

    protected async Task HandleTheDelivery()
    {
        try
        {
            await _observer.Handle(Partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, DeliveredEvent)]);
        }
        finally
        {
            _unanswered.TrySetCanceled();
        }
    }
}
