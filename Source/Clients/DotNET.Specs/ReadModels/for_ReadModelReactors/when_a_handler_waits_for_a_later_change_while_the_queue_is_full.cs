// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactors;

public class when_a_handler_waits_for_a_later_change_while_the_queue_is_full : given.watched_reactors
{
    readonly TaskCompletionSource _thirdSeen = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IDisposable _watcher;

    protected override ReadModelReactorOptions Options => new()
    {
        MaxConcurrency = 1,
        MaxPendingInvocations = 1,
        PendingInvocationsWaitTimeout = TimeSpan.FromMilliseconds(200)
    };

    protected override async Task Handle(ReadModelChangeType changeType, EventContext context)
    {
        if (context.EventSourceId.Value == "first")
        {
            await _thirdSeen.Task;
        }
    }

    void Establish()
    {
        // Subscribed after the reactors, so the full queue holds this subscriber back with the blocked producer.
        _watcher = _frames.Subscribe(changeset =>
        {
            if (changeset.ModelKey.Value == "third")
            {
                _thirdSeen.TrySetResult();
            }
        });
    }

    async Task Because()
    {
        Emit(ReadModelChangeType.Modified, "first");
        Emit(ReadModelChangeType.Modified, "second");
        await Task.Run(() => Emit(ReadModelChangeType.Modified, "third")).WaitAsync(TimeSpan.FromSeconds(10));
        await WaitForInvocations(3);
    }

    [Fact] void should_admit_the_change_after_the_wait_and_deliver_each_change_once_in_order() =>
        string.Join(',', _contexts.Select(context => context.EventSourceId.Value)).ShouldEqual("first,second,third");

    void Destroy() => _watcher.Dispose();
}
