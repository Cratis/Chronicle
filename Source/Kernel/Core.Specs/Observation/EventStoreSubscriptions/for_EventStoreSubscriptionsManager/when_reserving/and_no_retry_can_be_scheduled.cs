// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Moq;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_reserving;

public class and_no_retry_can_be_scheduled : given.a_manager_reading_durable_records
{
    Exception _failure;
    EventStoreSubscriptionDefinition _definition;

    async Task Establish()
    {
        await CreateManager();
        _definition = Definition();
        _history.Commit(_definition);
        _history.FailRead = true;
        _silo.ReminderRegistry.Mock
            .Setup(_ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), ReminderName, It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
            .ThrowsAsync(new InvalidOperationException("reminders unavailable"));
    }

    async Task Because() => _failure = await Catch.Exception(() => _manager.Reserve(_definition, Guid.NewGuid()));

    [Fact] void should_fail_the_caller() => _failure.ShouldBeOfExactType<EventStoreSubscriptionRetryNotScheduled>();
}
