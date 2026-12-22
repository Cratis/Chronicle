// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Orleans.Hosting.for_ChronicleServerStartupTask.given;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_waiting_until_subscribed;

public class and_the_registration_remains_missing : Specification
{
    const string TargetEventStore = "Lobby";
    static readonly EventStoreSubscriptionId _subscriptionId = new("missing");

    readonly an_immediate_time_provider _clock = new();
    readonly List<double> _readTimes = [];
    EventStoreSubscriptionsManager _manager;
    Exception _error;

    async Task Establish()
    {
        var silo = new TestKitSilo();
        var storage = silo.AddEventStoreStorage();
        silo.AddObserverDefinitions(storage);
        var history = silo.AddCommittedSubscriptions(storage, TargetEventStore);
        var startedAt = _clock.GetTimestamp();
        history.Store.When(store => store.Get(_subscriptionId)).Do(_ => _readTimes.Add(_clock.GetElapsedTime(startedAt).TotalMilliseconds));
        silo.AddService(Substitute.For<ILocalSiloDetails>());
        _manager = await silo.CreateGrainAsync<EventStoreSubscriptionsManager>(TargetEventStore);
        _manager.PollingTimeProvider = _clock;
    }

    async Task Because() =>
        _error = await Catch.Exception(() => _manager.WaitUntilSubscribed(_subscriptionId, TimeSpan.FromMilliseconds(900)))
            .WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);

    [Fact]
    void should_double_time_between_polls_to_250_ms_without_extending_the_deadline()
    {
        _error.ShouldBeOfExactType<TimeoutException>();

        // Reconciliation and the readiness check can both read the row in the same poll.
        _readTimes.Distinct().ShouldEqual(new[] { 0d, 10, 30, 70, 150, 310, 560, 810, 900 });
    }
}
