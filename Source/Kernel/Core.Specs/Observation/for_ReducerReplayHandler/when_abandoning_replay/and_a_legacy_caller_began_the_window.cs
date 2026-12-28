// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_abandoning_replay;

public class and_a_legacy_caller_began_the_window : given.a_reducer_replay_handler
{
    readonly ObserverReplayFence _fence = new();
    IReplayContexts _contexts;

    async Task Establish()
    {
        _contexts = new Storage.InMemory.ReadModels.ReplayContexts();
        _namespaceStorage.ReplayContexts.Returns(_contexts);
        await _fence.Open(_observerDetails, resume: false, async () => [await _handler.BeginReplayFor(_observerDetails)]);
    }

    async Task Because()
    {
        var removed = _observerDetails with { ReplayJobId = Guid.NewGuid() };
        await _fence.Abandon(removed, mayClose => _handler.AbandonReplayFor(removed, mayClose));
    }

    [Fact] Task should_stop_writing_to_the_replay_container() => _sink.Received(1).LeaveReplay(_owner);
    [Fact] async Task should_evict_the_context() => (await _contexts.TryGet(_readModelIdentifier)).TryGetError(out _).ShouldBeTrue();
}
