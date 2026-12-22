// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

public class for_a_former_source_below_the_release_floor : given.a_manager_reading_durable_records
{
    const string CleanupReminder = $"event-store-subscription-cleanup:{SubscriptionName}#Source";

    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager();
        _observersAreSubscribed = true;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_observer_only_when_the_published_row_names_the_source(bool rowNamesSource)
    {
        if (rowNamesSource)
        {
            await _manager.Add(Definition());
            await Tick();
        }
        else
        {
            _history.Commit(Definition(EventType, SecondEventType));
        }

        await _manager.ReceiveReminder(CleanupReminder, default);

        (await ObserverOf("Tenant1").GetSubscription()).IsSubscribed.ShouldEqual(rowNamesSource);
    }
}
