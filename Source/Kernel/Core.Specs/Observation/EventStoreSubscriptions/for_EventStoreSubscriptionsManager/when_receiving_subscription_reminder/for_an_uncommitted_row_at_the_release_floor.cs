// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

public class for_an_uncommitted_row_at_the_release_floor : given.a_manager_reading_durable_records
{
    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager();
        await _manager.Add(Definition());
        _releases.Summarize().Returns(AtFloor);
    }

    Task Because() => Tick();

    [Fact] async Task should_remove_the_row() => (await _history.Store.Get(SubscriptionName)).ShouldBeNull();
    [Fact] void should_warn_once_naming_the_subscription() => _logger.Warnings.Count(message => message.Contains($"'{SubscriptionName}'", StringComparison.Ordinal)).ShouldEqual(1);
}
