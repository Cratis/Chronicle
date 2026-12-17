// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_waking_pending_scheduled_appends_fails : given.a_startup_task
{
    IScheduledAppends _scheduler;

    void Establish()
    {
        var schedules = Substitute.For<IScheduledAppendsStorage>();
        schedules.GetNextDue().Returns(Task.FromResult<DateTimeOffset?>(DateTimeOffset.UnixEpoch));
        _namespaceStorage.ScheduledAppends.Returns(schedules);
        _scheduler = Substitute.For<IScheduledAppends>();
        _scheduler.Wake().Returns(Task.FromException(new InvalidOperationException("storage unavailable")));
        ScheduledAppendsKey.Resolve(_grainFactory, _eventStore, _namespace).Returns(_scheduler);
    }

    Task Because() => Execute();

    [Fact] void should_try_to_wake_them() => _scheduler.Received(1).Wake();
    [Fact] void should_go_on_rehydrating_the_namespace() => _reactors.Received(1).DiscoverAndRegister(_eventStore, _namespace, Arg.Any<CancellationToken>());
}
