// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_executing;

public class and_background_work_aborts : given.a_startup_task_with_metrics
{
    protected override TimeProvider GetTimeProvider() => new FailingTimerProvider();

    void Establish() => _namespaces.EnsureDefault().Returns(Task.FromException(new IOException()));

    Task Because() => Execute();

    [Fact] void should_abort_the_background_work() => LogEntries.Any(_ => _.Event == nameof(ChronicleServerStartupTaskLogging.DeferredStartupWorkAborted)).ShouldBeTrue();
    [Fact] void should_report_no_background_metrics() => ShouldNotReportBackgroundWork();

    sealed class FailingTimerProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            dueTime == Timeout.InfiniteTimeSpan ? Substitute.For<ITimer>() : throw new InvalidOperationException();
    }
}
