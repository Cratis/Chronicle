// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_releasing_a_reservation;

public class after_a_newer_reservation_failed : given.a_manager_reading_durable_records
{
    readonly Guid _newerToken = Guid.NewGuid();
    readonly EventStoreSubscriptionDefinition _committed = Definition();
    bool _olderReleased;
    EventStoreSubscriptionDefinition _definitionAfterOlderRelease;
    bool _newerReleased;
    EventStoreSubscriptionDefinition _definitionAfterNewerRelease;

    async Task Establish()
    {
        await CreateManager();
        await _manager.Add(_committed);
        var olderToken = Guid.NewGuid();
        await _manager.Reserve(_committed with { SourceEventStore = "Older" }, olderToken);
        await _manager.Reserve(_committed with { SourceEventStore = "Newer" }, _newerToken);
        _olderReleased = await _manager.ReleaseReservation(SubscriptionName, olderToken);
        _definitionAfterOlderRelease = (await _manager.GetSubscriptionDefinitions()).Single();
    }

    async Task Because()
    {
        _newerReleased = await _manager.ReleaseReservation(SubscriptionName, _newerToken);
        _definitionAfterNewerRelease = (await _manager.GetSubscriptionDefinitions()).Single();
    }

    [Fact] void should_reject_the_older_token() => _olderReleased.ShouldBeFalse();

    [Fact] void should_leave_the_newer_reservation_intact_after_the_older_release() => _definitionAfterOlderRelease.SourceEventStore.Value.ShouldEqual("Newer");

    [Fact] void should_accept_the_newer_token() => _newerReleased.ShouldBeTrue();

    [Fact] void should_restore_the_original_committed_definition() => _definitionAfterNewerRelease.ShouldEqual(_committed);
}
