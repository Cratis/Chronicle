// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_abandoning_replay;

public class and_a_replacement_has_opened : given.a_reducer_replay_handler
{
    readonly ObserverReplayFence _fence = new();
    ObserverDetails _cancelled;
    ReplayContext _replacement;
    IReplayContexts _contexts;

    async Task Establish()
    {
        _contexts = new Storage.InMemory.ReadModels.ReplayContexts();
        _namespaceStorage.ReplayContexts.Returns(_contexts);
        _cancelled = _observerDetails with { ReplayJobId = Guid.NewGuid() };
        await Open(_cancelled);

        // Ownership was verified by the cancellation before the replacement opened on this silo.
        await Open(_observerDetails with { ReplayJobId = Guid.NewGuid() });
        (await _contexts.TryGet(_readModelIdentifier)).TryPickT0(out _replacement, out _).ShouldBeTrue();
    }

    Task Because() => _fence.Close(_cancelled, mayClose => _handler.AbandonReplayFor(_cancelled, mayClose));

    [Fact] async Task should_leave_the_replacement_window_and_context_intact()
    {
        await _sink.DidNotReceive().LeaveReplay();
        (await _contexts.TryGet(_readModelIdentifier)).TryPickT0(out var current, out _).ShouldBeTrue();
        current.ShouldEqual(_replacement);
    }

    Task Open(ObserverDetails observer) => _fence.Open(observer, resume: false, async () =>
        !(await _handler.BeginReplayFor(observer)).TryGetError(out _));
}
