// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.for_a_client_running_with_a_debugger.given;

/// <summary>
/// A catch-up step delivering to a client reactor whose client runs with a debugger attached. The configured subscriber
/// timeout is short and no abandoned delivery hold is configured, so only the debugger policy can keep the step waiting.
/// </summary>
public class a_job_step_delivering_to_a_debugged_client : for_HandleEventsForPartition.given.a_performing_job_step
{
    protected static readonly Key PausedPartition = "some-partition";
    protected static readonly SiloAddress ClientSilo = SiloAddress.FromParsableString("127.0.0.1:11111@1");
    protected IReactorObserverSubscriber _client;
    protected ObserverSubscription _subscription;

    void Establish()
    {
        var target = new ObserverSubscriberTarget(ClientSilo, new ConnectedClient { ConnectionId = "A", IsRunningWithDebugger = true });
        _subscription = new ObserverSubscription(_performState.ObserverKey.ObserverId, _performState.ObserverKey, [], typeof(IReactorObserverSubscriber), ClientSilo) { Targets = [target] };
        _observer.GetSubscription().Returns(_subscription);
        _observersConfig = new Observers { SubscriberTimeout = 1, AbandonedDeliveryHold = 0 };
        _jobStep.TransientRetryDelay = TimeSpan.Zero;
        _client = Substitute.For<IReactorObserverSubscriber>();
        _silo.AddProbe(_ => _client);
        _jobStep.SetupForTesting(_observer, _client, PausedPartition.ToString(), _subscription);
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(first_event_sequence_number)]);
    }

    /// <summary>
    /// Fences the partition the way a live delivery that stopped waiting for the paused client leaves it.
    /// </summary>
    /// <returns>The fence of the paused live delivery.</returns>
    protected DeliveryFence FencePausedLiveDelivery()
    {
        var key = _subscription.GetSubscriberKeyFor(PausedPartition, ClientSilo);
        var fence = new DeliveryFence(PausedPartition, DateTimeOffset.UtcNow + ObserverSubscriberResponseTimeout.Ceiling, [new(typeof(IReactorObserverSubscriber).AssemblyQualifiedName!, key.ToString(), "A", ClientSilo.ToParsableString())]);
        _observer.GetDeliveryFences().Returns([fence]);
        return fence;
    }
}
