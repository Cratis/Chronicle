// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks.when_settling_a_replacement;

/// <summary>
/// The job of a replay stopped or died, so nothing ended its window. Starting a new replay is what ends the wait.
/// </summary>
public class and_a_new_replay_begins_after_the_old_one_stopped : given.a_sink_with_an_open_window
{
    ISink _whileStopped;
    ISink _forNewReplay;

    async Task Because()
    {
        ISinks sinks = _sinks;
        await sinks.GetFor(_model);
        _whileStopped = await sinks.GetFor(_changed);
        await sinks.SettleReplacement(_changed, true);
        _forNewReplay = await sinks.GetFor(_changed);
    }

    [Fact] void should_keep_the_old_sink_while_the_replay_is_stopped() => _whileStopped.ShouldEqual(_sink);
    [Fact] async Task should_take_the_old_sink_out_of_replay() => await _sink.Received(1).LeaveReplay();
    [Fact] void should_give_the_new_replay_the_new_definition() => _forNewReplay.ShouldEqual(_replacement);
}
