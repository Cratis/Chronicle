// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_a_silent_server_answers_later : given.a_registered_read_model
{
    int _startedWhileSilent;

    async Task Establish()
    {
        OneServerIsSilent();
        await _manager.Register([_moved]);
        _startedWhileSilent = StartedReplays;
        EveryServerAnswers();
    }

    Task Because() => _silo.TimerRegistry.FireAllAsync();

    [Fact] void should_not_start_the_replays_before_the_answer() => _startedWhileSilent.ShouldEqual(0);
    [Fact] void should_start_the_replays_once() => StartedReplays.ShouldEqual(1);
    [Fact] void should_stop_the_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
    [Fact] async Task should_consider_the_definition_registered() => (await _manager.IsUnchanged([_moved])).ShouldBeTrue();
}
