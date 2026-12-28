// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

[PerFactSpecificationLifecycle]
public class for_a_row_that_differs_from_its_registration_at_the_release_floor : given.a_manager_reading_durable_records
{
    IEnumerable<string> Warnings => _logger.Warnings.Where(message => message.Contains($"'{SubscriptionName}'", StringComparison.Ordinal));

    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager(() => SeedPublishedRegistration(Definition()));
    }

    [Fact]
    async Task should_warn_once_naming_subscription_and_target_when_the_change_was_never_committed()
    {
        await _manager.Add(Definition(EventType, SecondEventType));

        await ReachFloor();

        (await _history.Store.Get(SubscriptionName))!.EventTypes.ShouldContainOnly(EventType);
        Warnings.Count().ShouldEqual(1);
        Warnings.Single().ShouldContain("'Target'");
    }

    [Fact]
    async Task should_not_warn_when_the_row_is_an_earlier_registration()
    {
        _history.Commit(Definition(EventType, SecondEventType));

        await ReachFloor();

        (await _history.Store.Get(SubscriptionName))!.EventTypes.ShouldContainOnly(EventType, SecondEventType);
        Warnings.ShouldBeEmpty();
    }

    Task ReachFloor()
    {
        _releases!.Summarize().Returns(AtFloor);
        return Tick();
    }
}
