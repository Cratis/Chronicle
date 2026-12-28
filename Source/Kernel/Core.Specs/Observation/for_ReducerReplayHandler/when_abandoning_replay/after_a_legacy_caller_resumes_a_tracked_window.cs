// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_abandoning_replay;

public class after_a_legacy_caller_resumes_a_tracked_window : given.a_reducer_replay_handler
{
    readonly ObserverReplayFence _fence = new();
    IReplayContexts _contexts;
    bool _foreignCallerMayFinalize;

    async Task Establish()
    {
        _contexts = new Storage.InMemory.ReadModels.ReplayContexts();
        _namespaceStorage.ReplayContexts.Returns(_contexts);
        var owner = _observerDetails with { ReplayJobId = Guid.NewGuid() };
        await _fence.Open(owner, resume: false, async () => [await _handler.BeginReplayFor(owner)]);
        (await _contexts.TryGet(_readModelIdentifier)).TryPickT0(out _replayContext, out _).ShouldBeTrue();
    }

    async Task Because()
    {
        await _fence.Open(_observerDetails, resume: true, async () => [await _handler.ResumeReplayFor(_observerDetails)]);
        var foreign = _observerDetails with { ReplayJobId = Guid.NewGuid() };
        _foreignCallerMayFinalize = await _fence.Close(foreign, mayClose => Task.FromResult(mayClose), allowUntracked: true);
        await _fence.Abandon(_observerDetails, mayClose => _handler.AbandonReplayFor(_observerDetails, mayClose));
    }

    [Fact] async Task should_allow_the_legacy_caller_to_resume_and_close_without_transferring_ownership()
    {
        await _sink.Received(1).ResumeReplay(_replayContext);
        _foreignCallerMayFinalize.ShouldBeFalse();
        await _sink.Received(1).LeaveReplay(_owner);
        (await _contexts.TryGet(_readModelIdentifier)).TryGetError(out _).ShouldBeTrue();
    }
}
