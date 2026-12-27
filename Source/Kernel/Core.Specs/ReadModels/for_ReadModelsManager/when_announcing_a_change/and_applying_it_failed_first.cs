// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

/// <summary>
/// The new definition is stored, but this server could not apply it. The next registration must still start the replays.
/// </summary>
public class and_applying_it_failed_first : given.a_registered_read_model
{
    Exception _error;
    int _announcementsAfterFailure;

    async Task Establish()
    {
        _readModelGrain.SetDefinition(Arg.Any<ReadModelDefinition>()).Returns(Task.FromException(new TimeoutException("Storage unavailable")));
        _error = await Catch.Exception(() => _manager.Register([_moved]));
        await _silo.TimerRegistry.FireAllAsync();
        _announcementsAfterFailure = Announcements;
        _readModelGrain.SetDefinition(Arg.Any<ReadModelDefinition>()).Returns(Task.CompletedTask);
        _order.Clear();
    }

    Task Because() => _manager.Register([_moved with { }]);

    [Fact] void should_surface_the_failure() => _error.ShouldNotBeNull();
    [Fact] void should_not_announce_what_is_not_applied() => _announcementsAfterFailure.ShouldEqual(0);
    [Fact] void should_apply_announce_and_start_the_replays() => _order.ShouldEqual(["set-definition", "announce", "start"]);
}
