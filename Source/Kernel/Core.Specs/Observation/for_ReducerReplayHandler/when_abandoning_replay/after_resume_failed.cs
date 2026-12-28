// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_abandoning_replay;

public class after_resume_failed : given.a_reducer_replay_handler
{
    readonly ObserverReplayFence _fence = new();

    async Task Establish()
    {
        _observerDetails = _observerDetails with { ReplayJobId = Guid.NewGuid() };
        _replayContext = _replayContext with { ReplayJobId = _observerDetails.ReplayJobId };
        _replayContexts.TryGet(_readModelIdentifier).Returns(_replayContext);
        _sink.ResumeReplay(_replayContext).Returns(Task.FromException(new InvalidOperationException()));

        await _fence.Open(_observerDetails, resume: true, async () => [await _handler.ResumeReplayFor(_observerDetails)]);
    }

    Task Because() => _fence.Close(_observerDetails, mayClose => _handler.AbandonReplayFor(_observerDetails, mayClose));

    [Fact] async Task should_leave_the_replay_window() => await _sink.Received(1).LeaveReplay(_owner);
}
