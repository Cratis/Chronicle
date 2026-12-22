// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Moq;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_discovering;

public class and_a_registration_was_committed_without_a_trigger : given.a_manager_reading_durable_records
{
    const string DiscoveryReminder = "event-store-subscriptions-discovery";

    async Task Establish()
    {
        await CreateManager();
        await SeedPublishedRegistration(Definition());
    }

    async Task Because() => await _manager.ReceiveReminder(DiscoveryReminder, default);

    [Fact] void should_keep_the_discovery_reminder_registered_after_a_successful_discovery() => _silo.ReminderRegistry.Mock.Verify(_ =>
        _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), DiscoveryReminder, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15)),
        Times.Once);

    [Fact] void should_subscribe_every_namespace_of_the_committed_registration() => Namespaces.All(WasSubscribed).ShouldBeTrue();
}
