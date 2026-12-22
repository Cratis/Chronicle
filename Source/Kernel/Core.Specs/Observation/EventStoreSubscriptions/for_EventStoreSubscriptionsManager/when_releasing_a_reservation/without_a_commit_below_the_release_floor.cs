// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_releasing_a_reservation;

public class without_a_commit_below_the_release_floor : given.a_manager_reading_durable_records
{
    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_publish_the_reserved_definition(bool hasOlderRow)
    {
        if (hasOlderRow)
        {
            await SeedPublishedRegistration(Definition());
            _observersAreSubscribed = true;
        }

        var reservation = Guid.NewGuid();
        var updated = Definition(EventType, SecondEventType);
        await _manager.Reserve(updated, reservation);
        await _manager.ReleaseReservation(updated.Identifier, reservation);

        var published = await _history.Store.Get(updated.Identifier);
        if (hasOlderRow)
        {
            published!.EventTypes.ShouldContainOnly(EventType);
            _history.FailRead = true;
            await _manager.WaitUntilSubscribed(updated.Identifier, TimeSpan.Zero);
        }
        else
        {
            published.ShouldBeNull();
        }
    }
}
