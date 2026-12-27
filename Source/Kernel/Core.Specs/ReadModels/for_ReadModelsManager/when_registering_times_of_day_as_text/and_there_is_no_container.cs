// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering_times_of_day_as_text;

public class and_there_is_no_container : given.read_models_with_times_of_day
{
    static readonly ReadModelDefinition _passive = ReadModelIn(SinkTypeId.None, "passive", TimeOfDayFormat.Date);
    static readonly ReadModelDefinition _publisher = DefinitionFor("publisher", "publisher") with
    {
        Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.EventSequence, new EventSequenceSinkConfiguration(new EventType("TotalChanged", EventTypeGeneration.First), null, true))
    };

    Task Establish() => _manager.Register([_passive, _publisher]);

    Task Because() => _manager.Register([_passive with { TimesOfDay = TimeOfDayFormat.Text }, _publisher with { TimesOfDay = TimeOfDayFormat.Text }]);

    [Fact] void should_not_ask_any_sink() => _sinks.DidNotReceiveWithAnyArgs().EnsureCanKeepTimesOfDayAsText(default!);
    [Fact] void should_not_request_or_start_replays() => _sinkChangeReplays.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_warn() => _log.Warnings.ShouldBeEmpty();
}
