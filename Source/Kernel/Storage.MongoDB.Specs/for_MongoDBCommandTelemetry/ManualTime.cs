// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

sealed class ManualTime : TimeProvider
{
    readonly List<Action> _callbacks = [];

    public long Timestamp { get; set; }

    public int TimersCreated => _callbacks.Count;

    public bool FlowSuppressedAtTimerCreation { get; private set; }

    public override long TimestampFrequency => 1000;

    public override long GetTimestamp() => Timestamp;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        FlowSuppressedAtTimerCreation = ExecutionContext.IsFlowSuppressed();
        _callbacks.Add(() => callback(state));
        return new ManualTimer();
    }

    public void Advance(TimeSpan duration) => Timestamp += (long)duration.TotalMilliseconds;

    public void FireTimers()
    {
        foreach (var callback in _callbacks)
        {
            callback();
        }
    }

    sealed class ManualTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
