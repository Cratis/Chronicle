// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;
using Moq;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_adding;

public class below_the_release_floor_after_the_due_refresh_has_run : given.a_manager_reading_durable_records
{
    static readonly TimeSpan _refreshDelay = TimeSpan.FromMilliseconds(100);

    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager();
        await _manager.Add(Definition());
        await Tick();
        _silo.ReminderRegistry.Mock.Invocations.Clear();
    }

    async Task Because() => await _manager.Add(Definition());

    [Fact]
    void should_schedule_a_new_refresh() => VerifyRefreshesScheduled(Times.Once());

    void VerifyRefreshesScheduled(Times times) => _silo.ReminderRegistry.Mock.Verify(
        _ => _.RegisterOrUpdateReminder(It.IsAny<GrainId>(), ReminderName, _refreshDelay, It.IsAny<TimeSpan>()),
        times);
}
