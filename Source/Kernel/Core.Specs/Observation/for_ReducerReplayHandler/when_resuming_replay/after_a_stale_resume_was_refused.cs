// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_resuming_replay;

public class after_a_stale_resume_was_refused : given.a_reducer_replay_handler
{
    readonly ObserverReplayFence _fence = new();

    async Task Establish()
    {
        _observerDetails = _observerDetails with { ReplayJobId = Guid.NewGuid() };
        _replayContext = _replayContext with { ReplayJobId = _observerDetails.ReplayJobId };
        _replayContexts.TryGet(_readModelIdentifier).Returns(_replayContext);

        await Resume(_observerDetails with { ReplayJobId = Guid.NewGuid() });
    }

    Task Because() => Resume(_observerDetails);

    [Fact] async Task should_resume_the_replacement_window() => await _sink.Received(1).ResumeReplay(_replayContext);

    Task Resume(ObserverDetails observer) => _fence.Open(observer, resume: true, async () => [await _handler.ResumeReplayFor(observer)]);
}
