// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_rehydrating_scheduled_appends : given.a_startup_task
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task should_only_wake_a_namespace_with_a_pending_schedule(bool supported, bool pending)
    {
        var schedules = Substitute.For<IScheduledAppendsStorage>();
        schedules.GetNextDue().Returns(Task.FromResult<DateTimeOffset?>(pending ? DateTimeOffset.UnixEpoch : null));
        _namespaceStorage.ScheduledAppends.Returns(_ => supported ? schedules : throw new ScheduledAppendsStorageNotSupported());
        var scheduler = Substitute.For<IScheduledAppends>();
        ScheduledAppendsKey.Resolve(_grainFactory, _eventStore, _namespace).Returns(scheduler);

        await Execute();

        _ = scheduler.Received(pending ? 1 : 0).Wake();
        _ = _reactors.Received(1).DiscoverAndRegister(_eventStore, _namespace, Arg.Any<CancellationToken>());
    }
}
