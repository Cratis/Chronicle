// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_it_is_registered_again_after_a_server_was_silent : given.a_registered_read_model
{
    async Task Establish()
    {
        OneServerIsSilent();
        await _manager.Register([_moved]);
        EveryServerAnswers();
        _order.Clear();
    }

    Task Because() => _manager.Register([_moved with { }]);

    [Fact] void should_only_announce_it_and_start_the_replays() => _order.ShouldEqual(["announce", "start"]);
    [Fact] void should_stop_the_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
