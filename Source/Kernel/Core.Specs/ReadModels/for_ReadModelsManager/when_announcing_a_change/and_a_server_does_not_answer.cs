// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_a_server_does_not_answer : given.a_registered_read_model
{
    Exception _error;
    bool _isUnchanged;

    void Establish() => OneServerIsSilent();

    async Task Because()
    {
        _error = await Catch.Exception(() => _manager.Register([_moved]));
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
        _isUnchanged = await _manager.IsUnchanged([_moved]);
    }

    [Fact] void should_register_the_definition() => _error.ShouldBeNull();
    [Fact] void should_not_start_the_replays() => StartedReplays.ShouldEqual(0);
    [Fact] void should_announce_it_again() => Announcements.ShouldEqual(3);
    [Fact] void should_keep_one_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(1);
    [Fact] void should_let_the_next_registration_through() => _isUnchanged.ShouldBeFalse();
    [Fact] void should_warn_once_with_the_server() => _logger.Count(LogLevel.Warning, SilentServer).ShouldEqual(1);
    [Fact] void should_name_the_read_model_in_the_warning() => _logger.Count(LogLevel.Warning, "read model 'orders'").ShouldEqual(1);
}
