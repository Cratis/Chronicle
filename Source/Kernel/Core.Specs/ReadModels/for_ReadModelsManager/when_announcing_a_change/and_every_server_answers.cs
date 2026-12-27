// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_every_server_answers : given.a_registered_read_model
{
    bool _isUnchanged;

    async Task Because()
    {
        await _manager.Register([_moved]);
        _isUnchanged = await _manager.IsUnchanged([_moved]);
    }

    [Fact] void should_announce_the_read_model() => _announcer.Received(1).Announce(_eventStore, Arg.Is<IEnumerable<ReadModelIdentifier>>(_ => _.Single() == "orders"));
    [Fact] void should_announce_after_applying_it_here_and_before_starting_the_replays() => _order.ShouldEqual(["set-definition", "announce", "start"]);
    [Fact] void should_not_keep_a_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
    [Fact] void should_consider_the_definition_registered() => _isUnchanged.ShouldBeTrue();
}
