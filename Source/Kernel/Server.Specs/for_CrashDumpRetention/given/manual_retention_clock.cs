// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_CrashDumpRetention.given;

internal sealed class manual_retention_clock : TimeProvider
{
    readonly TaskCompletionSource<Action> _timer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    long _timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => Interlocked.Read(ref _timestamp);
    public override DateTimeOffset GetUtcNow() => a_dump_directory.NewestWrite.AddMinutes(1).AddTicks(GetTimestamp());

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _timer.TrySetResult(() => callback(state));
        return Substitute.For<ITimer>();
    }

    internal void AdvancePastBudget() => Interlocked.Add(ref _timestamp, TimeSpan.FromSeconds(5).Ticks);

    internal async Task Expire()
    {
        var fire = await _timer.Task.WaitAsync(TimeSpan.FromSeconds(5), System);
        AdvancePastBudget();
        fire();
    }
}
