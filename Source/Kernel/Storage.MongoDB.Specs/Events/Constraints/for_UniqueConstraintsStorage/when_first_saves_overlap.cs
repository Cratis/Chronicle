// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Events.Constraints.for_UniqueConstraintsStorage;

public class when_first_saves_overlap : given.controllable_unique_constraint_indexes
{
    readonly TaskCompletionSource<IEnumerable<string>> _create = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _cancelledFailure;
    bool _otherSaveWaitedForIndexes;

    void Establish() => SetUpIndexCreation(_create.Task.WaitAsync);

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        var first = Save(cancellation.Token);
        var other = Save();
        await cancellation.CancelAsync();
        _cancelledFailure = await Record.ExceptionAsync(() => first);
        _otherSaveWaitedForIndexes = !other.IsCompleted;
        _create.SetResult(["value"]);
        await other;
    }

    [Fact] Task should_create_indexes_once() => ShouldHaveCreatedIndexes(1);
    [Fact] void should_cancel_only_the_callers_wait() => (_cancelledFailure is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_wait_for_indexes_to_be_ready() => _otherSaveWaitedForIndexes.ShouldBeTrue();
    [Fact] Task should_only_write_the_claim_that_was_not_cancelled() => ShouldHaveSaved(1);
}
