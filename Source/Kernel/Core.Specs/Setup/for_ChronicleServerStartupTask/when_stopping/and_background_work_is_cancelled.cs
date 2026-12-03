// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Orleans.Hosting.for_ChronicleServerStartupTask.when_stopping;

public class and_background_work_is_cancelled : given.a_startup_task_with_metrics
{
    readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _finishWarmup = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ILifecycleObserver _observer;

    void Establish()
    {
        _namespaces.EnsureDefault().Returns(_ =>
        {
            _started.TrySetResult();
            return _finishWarmup.Task;
        });
        var lifecycle = Substitute.For<ISiloLifecycle>();
        lifecycle.When(_ => _.Subscribe(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<ILifecycleObserver>()))
            .Do(call => _observer = call.Arg<ILifecycleObserver>());
        _startupTask.Participate(lifecycle);
    }

    async Task Because()
    {
        await ExecuteStartup();
        await _started.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await _observer.OnStop(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));
    }

    void Destroy() => _finishWarmup.TrySetResult();

    [Fact] void should_report_no_background_metrics() => ShouldNotReportBackgroundWork();
}
