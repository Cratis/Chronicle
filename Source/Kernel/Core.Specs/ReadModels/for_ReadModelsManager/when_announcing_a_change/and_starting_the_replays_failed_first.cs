// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_starting_the_replays_failed_first : given.a_registered_read_model
{
    Exception _error;

    async Task Establish()
    {
        _sinkChangeReplays.Start(Arg.Any<SinkChangeReplay>()).Returns(Task.FromException(new TimeoutException("Not started")), Task.CompletedTask);
        _error = await Catch.Exception(() => _manager.Register([_moved]));
    }

    Task Because() => _manager.Register([_moved with { }]);

    [Fact] void should_surface_the_failure() => _error.ShouldNotBeNull();
    [Fact] void should_start_the_replays_again() => StartedReplays.ShouldEqual(2);
    [Fact] void should_stop_the_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
