// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

public class when_keeping_times_in_the_format_of_the_container : for_SinkTimeModes.given.sink_time_modes
{
    Sink _sink;
    bool _beforeKnown;
    bool _afterKnown;

    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Text);
        var readModel = new ReadModelDefinition(
            "thing",
            Primary,
            "Thing",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new() },
            []);
        _sink = new Sink(readModel, _modes.Requested.Converter, _collections, _modes.Requested.ChangesetConverter, _modes.Requested.ExpandoObjectConverter, Substitute.For<IReadModelChangeStreams>())
        {
            TimeModes = _modes
        };
    }

    async Task Because()
    {
        _beforeKnown = _sink.KeepsTimeOfDayAsText;
        await _modes.Capture();
        _afterKnown = _sink.KeepsTimeOfDayAsText;
    }

    [Fact] void should_follow_the_requested_format_while_unknown() => _beforeKnown.ShouldBeFalse();
    [Fact] void should_follow_the_format_of_the_container_once_known() => _afterKnown.ShouldBeTrue();
}
