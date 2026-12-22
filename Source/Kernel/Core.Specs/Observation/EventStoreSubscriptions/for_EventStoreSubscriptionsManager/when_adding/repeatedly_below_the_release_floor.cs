// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;
using Moq;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class repeatedly_below_the_release_floor : given.a_manager_reading_durable_records
{
    static readonly TimeSpan _refreshDelay = TimeSpan.FromMilliseconds(100);

    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager();
        await _manager.Add(Definition());
    }

    async Task Because() => await _manager.Add(Definition(EventType, SecondEventType));

    [Fact]
    void should_not_push_back_the_refresh_that_is_already_due() => VerifyRefreshesScheduled(Times.Once());

    [Fact]
    async Task should_publish_the_latest_event_types() =>
        (await _history.Store.Get(SubscriptionName))!.EventTypes.ShouldContainOnly(EventType, SecondEventType);

    [Fact]
    async Task should_schedule_a_new_refresh_once_the_due_one_has_run()
    {
        await Tick();
        _silo.ReminderRegistry.Mock.Invocations.Clear();
        await _manager.Add(Definition());
        VerifyRefreshesScheduled(Times.Once());
    }

    void VerifyRefreshesScheduled(Times times) => _silo.ReminderRegistry.Mock.Verify(
        _ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), ReminderName, _refreshDelay, It.IsAny<TimeSpan>()),
        times);
}
