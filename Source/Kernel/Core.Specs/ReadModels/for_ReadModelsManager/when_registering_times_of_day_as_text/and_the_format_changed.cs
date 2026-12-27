// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering_times_of_day_as_text;

[PerFactSpecificationLifecycle]
public class and_the_format_changed : given.read_models_with_times_of_day
{
    [Theory]
    [InlineData(TimeOfDayFormat.Date, TimeOfDayFormat.Text, "now keeps")]
    [InlineData(TimeOfDayFormat.Text, TimeOfDayFormat.Date, "no longer keeps")]
    public async Task should_replay_and_warn_once(TimeOfDayFormat before, TimeOfDayFormat after, string expected)
    {
        await _manager.Register([ReadModelIn(WellKnownSinkTypes.MongoDB, timesOfDay: before)]);
        _sinkChangeReplays.ReceivedCalls().ShouldBeEmpty();
        _log.Warnings.ShouldBeEmpty();
        var changed = ReadModelIn(WellKnownSinkTypes.MongoDB, timesOfDay: after);

        await _manager.Register([changed]);
        await _manager.Register([changed]);

        await _sinkChangeReplays.Received(1).Request(_eventStore, (ReadModelIdentifier)"orders");
        await _sinkChangeReplays.Received(1).Start(Arg.Is<SinkChangeReplay>(_ => _.ReadModel == "orders"));
        _log.Warnings.Count.ShouldEqual(1);
        _log.Warnings[0].Message.ShouldContain(expected);
        (await _manager.GetDefinitions()).Single().TimesOfDay.ShouldEqual(after);
    }
}
