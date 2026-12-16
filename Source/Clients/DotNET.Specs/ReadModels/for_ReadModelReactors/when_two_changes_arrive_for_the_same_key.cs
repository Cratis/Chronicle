// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactors;

public class when_two_changes_arrive_for_the_same_key : given.watched_reactors
{
    readonly TaskCompletionSource _firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _otherKeyStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _secondStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ConcurrentQueue<string> _order = [];

    protected override ReadModelReactorOptions Options => new() { MaxConcurrency = 2 };

    protected override async Task Handle(ReadModelChangeType changeType, EventContext context)
    {
        switch (context.EventSourceId.Value)
        {
            case "first-cause":
                _order.Enqueue("first started");
                _firstStarted.SetResult();
                await _releaseFirst.Task;
                _order.Enqueue("first finished");
                break;
            case "second-cause":
                _order.Enqueue("second started");
                _secondStarted.SetResult();
                break;
            default:
                _otherKeyStarted.SetResult();
                break;
        }
    }

    async Task Because()
    {
        try
        {
            Emit(ReadModelChangeType.Added, "item", EventContext.EmptyWithEventSourceId("first-cause"));
            await _firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Emit(ReadModelChangeType.Modified, "item", EventContext.EmptyWithEventSourceId("second-cause"));
            Emit(ReadModelChangeType.Modified, "other");
            await _otherKeyStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            _releaseFirst.TrySetResult();
        }

        await _secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact] void should_finish_the_first_handler_before_starting_the_second() => _order.ShouldEqual(["first started", "first finished", "second started"]);
}
