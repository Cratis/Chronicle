// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.for_a_client_running_with_a_debugger.given;

/// <summary>
/// A catch-up sweep delivering to a client reactor that runs with a debugger attached. The configured subscriber
/// timeout is short, so only the debugger policy can keep the sweep waiting.
/// </summary>
public class a_sweep_delivering_to_a_debugged_client : Jobs.for_HandleEventsForObserver.given.a_performing_job_step
{
    protected const string PartitionMarker = "paused-partition";
    protected const ObserverType RegisteredType = ObserverType.Reactor;
    protected IReactorObserverSubscriber _client;

    protected virtual bool RunsWithDebugger => true;

    protected override void ConfigureBeforeActivation()
    {
        _performState.IsPrepared = true;
        _observer.GetInformation().Returns(new ObserverInformationSnapshot(
            ObserverDefinition.Empty with { Type = RegisteredType }, new(), true, DateTimeOffset.UnixEpoch));
    }

    void Establish()
    {
        var silo = SiloAddress.FromParsableString("127.0.0.1:11111@1");
        var target = new ObserverSubscriberTarget(silo, new ConnectedClient { ConnectionId = "A", IsRunningWithDebugger = RunsWithDebugger });
        var subscription = new ObserverSubscription(_performState.ObserverKey.ObserverId, _performState.ObserverKey, [], typeof(IReactorObserverSubscriber), silo) { Targets = [target] };
        _observer.GetSubscription().Returns(subscription);
        _observersConfig = new Observers { SubscriberTimeout = 1, AbandonedDeliveryHold = 0 };
        _jobStep.TransientRetryDelay = TimeSpan.Zero;
        _client = Substitute.For<IReactorObserverSubscriber>();
        _client.Drain().Returns(Task.CompletedTask);
        _silo.AddProbe(_ => _client);
        _eventCursor.Current.Returns([CreateEvent(1UL, PartitionMarker)]);
    }

    /// <summary>
    /// Prepares the activated step for performing.
    /// </summary>
    /// <returns>An awaitable task.</returns>
    protected async Task PrepareStep()
    {
        var request = new HandleEventsForObserverArguments(
            _performState.ObserverKey,
            RegisteredType,
            _performState.StartEventSequenceNumber,
            _performState.EndEventSequenceNumber,
            _performState.EventObservationState,
            []);
        (await _jobStep.Prepare(request)).IsSuccess.ShouldBeTrue();
    }
}
