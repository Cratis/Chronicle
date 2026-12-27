// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_beginning_replay;

/// <summary>
/// The job of the earlier replay stopped or died, so nothing ended its window. Starting a new replay ends the wait.
/// </summary>
public class and_a_new_replay_begins_during_a_window : given.a_replay_with_writes_waiting_in_a_replaced_sink
{
    async Task Because() => await _handler.BeginReplayFor(_observerDetails);

    [Fact] async Task should_take_the_old_sink_out_of_replay() => await _sink.Received(1).LeaveReplay();
    [Fact] async Task should_begin_the_new_replay_with_the_new_definition() => await _replacement.Received(1).BeginReplay(_replayContext);
}
