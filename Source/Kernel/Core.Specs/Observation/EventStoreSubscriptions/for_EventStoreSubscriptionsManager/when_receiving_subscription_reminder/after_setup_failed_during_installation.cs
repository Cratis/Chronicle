// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Moq;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

public class after_setup_failed_during_installation : given.a_manager_reading_durable_records
{
    async Task Establish()
    {
        await CreateManager();
        var definition = Definition();
        _history.Commit(definition);
        await _manager.Add(definition);
        var observer = ObserverOf("Tenant1");
        observer.ClearReceivedCalls();
        _recorded.UnionWith(Namespaces);
        _observersAreSubscribed = true;
        observer.IsSubscriptionEstablished().Returns(false, false, false, true);
        observer.GetSubscription().Returns(ObserverSubscription.Unsubscribed with
        {
            ObserverId = KeyFor("Tenant1").ObserverId,
            EventTypes = [EventType],
            SubscriberType = typeof(IEventStoreSubscriptionObserverSubscriber),
            Arguments = "Target"
        });

        await _manager.Add(definition);
        observer.ClearReceivedCalls();
    }

    Task Because() => Tick();

    [Fact] void should_log_the_installation_failure_without_failing_the_trigger() =>
        _logger.Failures.Single().Exception.ShouldBeOfExactType<EventStoreSubscriptionRefreshFailed>();

    [Fact] void should_preserve_the_logged_cause() => _logger.Failures.Single().Exception!.InnerException.ShouldBeOfExactType<InvalidOperationException>();

    [Fact] void should_schedule_a_retry() => _silo.ReminderRegistry.Mock.Verify(
        _ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), ReminderName, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15)),
        Times.Once);

    [Fact] void should_retry_the_committed_policy_even_when_the_observer_has_a_durable_record() => WasSubscribed("Tenant1").ShouldBeTrue();

    [Fact] async Task should_establish_the_observer() => (await ObserverOf("Tenant1").IsSubscriptionEstablished()).ShouldBeTrue();
}
