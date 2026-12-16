// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactors;

public class when_many_keys_have_slow_handlers : given.watched_reactors
{
    const int Limit = 2;
    const int Changes = 8;
    readonly TaskCompletionSource _slotsOccupied = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ConcurrentQueue<int> _concurrencyAtStart = [];
    int _running;
    int _finishedCount;

    protected override ReadModelReactorOptions Options => new() { MaxConcurrency = Limit };

    protected override async Task Handle(ReadModelChangeType changeType, EventContext context)
    {
        var running = Interlocked.Increment(ref _running);
        _concurrencyAtStart.Enqueue(running);
        if (running == Limit)
        {
            _slotsOccupied.TrySetResult();
        }

        await _release.Task;
        Interlocked.Decrement(ref _running);
        if (Interlocked.Increment(ref _finishedCount) == Changes)
        {
            _finished.SetResult();
        }
    }

    async Task Because()
    {
        try
        {
            for (var key = 0; key < Changes; key++)
            {
                Emit(ReadModelChangeType.Modified, key.ToString());
            }

            await _slotsOccupied.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            _release.TrySetResult();
        }

        await _finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact] void should_not_exceed_the_concurrency_limit() => _concurrencyAtStart.Max().ShouldEqual(Limit);
}
