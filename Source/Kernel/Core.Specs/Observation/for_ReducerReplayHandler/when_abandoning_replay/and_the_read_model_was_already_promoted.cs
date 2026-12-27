// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_abandoning_replay;

public class and_the_read_model_was_already_promoted : given.a_reducer_replay_handler
{
    void Establish()
    {
        _sinks.GetWithoutProvisioning(_readModel).Returns(_sink);
        _sink.GetContainerPresence(_replayContext.RevertContainerName).Returns(ContainerPresence.Present);
    }

    Task Because() => _handler.AbandonReplayFor(_observerDetails);

    [Fact]
    void should_record_the_version_moved_aside_after_leaving_and_before_forgetting_the_replay() => Received.InOrder(() =>
    {
        _sink.LeaveReplay();
        _replayManager.Replayed(_observerDetails.Key.ObserverId, _replayContext);
        _replayContexts.Evict(_readModelIdentifier);
    });
}
