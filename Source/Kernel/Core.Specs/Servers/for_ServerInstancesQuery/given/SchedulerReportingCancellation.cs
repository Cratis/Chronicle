// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Concurrency;
using System.Reactive.Disposables;

namespace Cratis.Chronicle.Servers.for_ServerInstancesQuery.given;

/// <summary>
/// Represents a virtual time scheduler that can run an action at the moment work that has not run yet is cancelled.
/// </summary>
public class SchedulerReportingCancellation : HistoricalScheduler
{
    Action? _onNextCancellation;

    public void OnNextCancellation(Action action) => _onNextCancellation = action;

    /// <inheritdoc/>
    public override IDisposable ScheduleAbsolute<TState>(TState state, DateTimeOffset dueTime, Func<IScheduler, TState, IDisposable> action)
    {
        var hasRun = false;
        var scheduled = base.ScheduleAbsolute(state, dueTime, (scheduler, current) =>
        {
            hasRun = true;
            return action(scheduler, current);
        });
        return Disposable.Create(() =>
        {
            scheduled.Dispose();
            if (!hasRun)
            {
                Interlocked.Exchange(ref _onNextCancellation, null)?.Invoke();
            }
        });
    }
}
