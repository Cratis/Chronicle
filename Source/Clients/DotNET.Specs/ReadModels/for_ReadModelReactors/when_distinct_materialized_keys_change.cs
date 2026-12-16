// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactors;

public class when_distinct_materialized_keys_change : given.materialized_reactors
{
    readonly TaskCompletionSource _bothStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _running;
    int _overlap;

    protected override ReadModelReactorOptions Options => new() { MaxConcurrency = 2 };

    protected override async Task Handle(Item model, ReadModelChangeType changeType)
    {
        if (changeType != ReadModelChangeType.Modified)
        {
            return;
        }

        if (Interlocked.Increment(ref _running) == 2)
        {
            _bothStarted.SetResult();
        }

        await _release.Task;
        Interlocked.Decrement(ref _running);
    }

    async Task Because()
    {
        try
        {
            _items[0] = _items[0] with { Name = "modified" };
            _items[1] = _items[1] with { Name = "modified" };
            _instances.OnNext(_items);
            await _bothStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            _overlap = _running;
        }
        finally
        {
            _release.TrySetResult();
        }
    }

    [Fact] void should_handle_the_two_keys_in_parallel() => _overlap.ShouldEqual(2);
}
