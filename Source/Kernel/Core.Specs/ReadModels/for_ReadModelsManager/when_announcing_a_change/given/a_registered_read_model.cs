// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change.given;

/// <summary>
/// A read model stored in the default sink, about to move to the sink named reporting, in a cluster where another server can be silent.
/// </summary>
public class a_registered_read_model : when_registering_a_read_model_again.given_named_sinks
{
    protected const string SilentServer = "S10.0.0.2:11111:7";
    protected static readonly ReadModelDefinition _moved = Orders("reporting");
    protected readonly List<string> _order = [];

    protected int Announcements => _announcer.ReceivedCalls().Count();

    protected int StartedReplays => _order.Count(_ => _ == "start");

    async Task Establish()
    {
        await _manager.Register([Orders()]);
        _announcer.ClearReceivedCalls();
        _announcer.When(_ => _.Announce(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ReadModelIdentifier>>())).Do(_ => _order.Add("announce"));
        _readModelGrain.When(_ => _.SetDefinition(Arg.Any<ReadModelDefinition>())).Do(_ => _order.Add("set-definition"));
        _sinkChangeReplays.When(_ => _.Start(Arg.Any<SinkChangeReplay>())).Do(_ => _order.Add("start"));
    }

    protected void EveryServerAnswers() =>
        _announcer.Announce(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ReadModelIdentifier>>()).Returns([]);

    protected void OneServerIsSilent() =>
        _announcer.Announce(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ReadModelIdentifier>>())
            .Returns([new UnansweredAnnouncement(SilentServer, new TimeoutException("No answer"))]);

    /// <summary>
    /// Lets the timer tick until nothing is pending. An answer given just before the tick may reach the manager a moment later.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task TickUntilNothingIsPending()
    {
        for (var tick = 0; tick < 500 && _silo.TimerRegistry.NumberOfActiveTimers > 0; tick++)
        {
            await _silo.TimerRegistry.FireAllAsync();
            await Task.Delay(10);
        }
    }
}
