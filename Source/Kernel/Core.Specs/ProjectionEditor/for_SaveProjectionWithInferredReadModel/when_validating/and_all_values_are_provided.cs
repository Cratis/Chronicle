// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.ProjectionEditor.for_SaveProjectionWithInferredReadModel.when_validating;

public class and_all_values_are_provided : Specification
{
    readonly CommandScenario<SaveProjectionWithInferredReadModel> _scenario = ChronicleCommandScenario.For<SaveProjectionWithInferredReadModel>();
    IReadModelsManager _readModels;
    CommandResult _result;

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        _scenario.Services.AddSingleton(storage);

        _readModels = Substitute.For<IReadModelsManager>();
        _readModels.GetDefinitions().Returns(Array.Empty<ReadModelDefinition>());
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IReadModelsManager>("some-event-store").Returns(_readModels);
        _scenario.Services.AddSingleton(grainFactory);
    }

    async Task Because() => _result = await _scenario.Validate(
        new SaveProjectionWithInferredReadModel("some-event-store", "some-namespace", "some declaration", "Some Read Model"));

    [Fact] void should_be_valid() => _result.ShouldBeValid();
    [Fact] async Task should_check_the_stores_read_model_definitions() => await _readModels.Received(1).GetDefinitions();
}
