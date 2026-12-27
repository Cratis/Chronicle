// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_the_servers_cannot_be_found : given.a_registered_read_model
{
    Exception _error;

    void Establish() => _announcer
        .Announce(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ReadModelIdentifier>>())
        .Returns(Task.FromException<IEnumerable<UnansweredAnnouncement>>(new TimeoutException("No membership")));

    async Task Because()
    {
        _error = await Catch.Exception(() => _manager.Register([_moved]));
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_register_the_definition() => _error.ShouldBeNull();
    [Fact] void should_not_start_the_replays() => StartedReplays.ShouldEqual(0);
    [Fact] void should_keep_trying() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(1);
    [Fact] void should_warn_once() => _logger.Count(LogLevel.Warning, "read model 'orders'").ShouldEqual(1);
}
