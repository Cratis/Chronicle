// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Moq;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_reserving;

public class with_unavailable_or_removed_history : given.a_manager_reading_durable_records
{
    [Fact]
    public async Task should_not_publish_before_an_append()
    {
        await CreateManager();
        await _manager.Reserve(Definition(), Guid.NewGuid());

        (await _manager.GetSubscriptionDefinitions()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task should_revoke_on_removal_even_if_history_is_temporarily_unavailable(bool release, bool failRead)
    {
        await CreateManager();
        var definition = Definition();
        _history.Commit(definition);
        await _manager.Add(definition);
        _observersAreSubscribed = true;
        _history.Commit(SubscriptionName, new EventStoreSubscriptionRemoved());
        _history.FailRead = failRead;
        var token = Guid.NewGuid();

        if (release)
        {
            (await _manager.ReleaseReservation(SubscriptionName, token)).ShouldBeFalse();
        }
        else
        {
            await _manager.Reserve(definition, token);
        }

        if (failRead)
        {
            _logger.Failures.Single().Exception.ShouldBeOfExactType<InvalidOperationException>();
            (await _history.Store.Get(definition.Identifier)).ShouldNotBeNull();
            await ObserverOf("Tenant1").DidNotReceive().UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>());
            _silo.ReminderRegistry.Mock.Verify(
                _ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), ReminderName, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15)),
                Times.Once);

            _history.FailRead = false;
            await Tick();
        }

        (await _history.Store.Get(definition.Identifier)).ShouldBeNull();
        await ObserverOf("Tenant1").Received(1).UnsubscribeIfInstallation(Arg.Any<SubscriptionInstallationId>());
    }
}
