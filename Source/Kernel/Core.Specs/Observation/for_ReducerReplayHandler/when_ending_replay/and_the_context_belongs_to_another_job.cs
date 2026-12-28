// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_ending_replay;

public class and_the_context_belongs_to_another_job : given.a_reducer_replay_handler
{
    Result<ICanHandleReplayForObserver.Error> _result;

    void Establish()
    {
        _observerDetails = _observerDetails with { ReplayJobId = Guid.NewGuid() };
        _replayContext = _replayContext with { ReplayJobId = Guid.NewGuid() };
        _replayContexts.TryGet(_readModelIdentifier).Returns(_replayContext);
    }

    async Task Because() => _result = await _handler.EndReplayFor(_observerDetails);

    [Fact] async Task should_leave_the_other_jobs_replay_untouched()
    {
        ErrorOf(_result).ShouldEqual(ICanHandleReplayForObserver.Error.CouldNotGetReplayContext);
        await _sink.DidNotReceive().EndReplay(_replayContext, _owner);
        await _replayContexts.DidNotReceive().Evict(_readModelIdentifier);
        await _replayContexts.DidNotReceive().Evict(_readModelIdentifier, Arg.Any<Guid?>());
        _reducerMediator.DidNotReceive().OnEndReplay(new ReducerId("TheReducer"), _observerDetails.Key.EventStore, _observerDetails.Key.Namespace);
    }
}
