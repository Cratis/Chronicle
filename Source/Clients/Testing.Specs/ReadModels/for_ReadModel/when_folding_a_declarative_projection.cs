// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModel;

public class when_folding_a_declarative_projection : Specification
{
    readonly EventSourceId _source = EventSourceId.New();
    readonly object[] _events = [new RemovableWidgetCreated("original"), new RemovableWidgetDeleted(), new RemovableWidgetCreated("restored")];
    RemovableWidget _expected;
    RemovableWidget _result;

    async Task Establish()
    {
        using var scenario = new ReadModelScenario<RemovableWidget>();
        await scenario.ProcessEventsFor(_source, _events);
        _expected = scenario.Instance!;
    }

    async Task Because() => _result = (await ReadModel.Fold<RemovableWidget>(_source, _events))!;

    [Fact] void should_restore_the_same_instance_as_the_scenario() => _result.ShouldEqual(_expected);
    [Fact] void should_restore_the_widget_under_its_source_identifier() => _result.ShouldEqual(new RemovableWidget(Guid.Parse(_source.Value), "restored"));
}
