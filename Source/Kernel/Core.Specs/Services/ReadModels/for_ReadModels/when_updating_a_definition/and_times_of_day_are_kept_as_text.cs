// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_updating_a_definition;

public class and_times_of_day_are_kept_as_text : given.all_dependencies
{
    IReadModelsManager _manager;

    void Establish()
    {
        _manager = Substitute.For<IReadModelsManager>();
        _manager.GetDefinitions().Returns([_readModelDefinition with { TimesOfDay = TimeOfDayFormat.Text }]);
        _grainFactory.GetGrain<IReadModelsManager>(Arg.Any<string>()).Returns(_manager);
    }

    Task Because() => _service.UpdateDefinition(new()
    {
        EventStore = "test-store",
        ReadModel = _readModelDefinition.ToContract()
    });

    [Fact]
    Task should_keep_the_stored_format() => _manager.Received(1).UpdateDefinition(Arg.Is<ReadModelDefinition>(_ => _.TimesOfDay == TimeOfDayFormat.Text));
}
