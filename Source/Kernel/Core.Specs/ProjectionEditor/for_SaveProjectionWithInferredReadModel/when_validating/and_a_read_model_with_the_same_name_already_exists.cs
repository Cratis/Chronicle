// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.ProjectionEditor.for_SaveProjectionWithInferredReadModel.when_validating;

public class and_a_read_model_with_the_same_name_already_exists : Specification
{
    readonly CommandScenario<SaveProjectionWithInferredReadModel> _scenario = ChronicleCommandScenario.For<SaveProjectionWithInferredReadModel>();
    readonly SaveProjectionWithInferredReadModel _command =
        new("some-event-store", "some-namespace", "some declaration", "Some Read Model");

    CommandResult _result;

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        _scenario.Services.AddSingleton(storage);

        var existingDefinition = new ReadModelDefinition(
            _command.ToIdentifier(),
            "SomeReadModel",
            "Some Read Model",
            ReadModelOwner.Server,
            ReadModelSource.User,
            ReadModelObserverType.Projection,
            "some-projection",
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>(),
            []);
        var readModels = Substitute.For<IReadModelsManager>();
        readModels.GetDefinitions().Returns(Task.FromResult<IEnumerable<ReadModelDefinition>>([existingDefinition]));
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IReadModelsManager>(_command.EventStore.Value).Returns(readModels);
        _scenario.Services.AddSingleton(grainFactory);
    }

    async Task Because() => _result = await _scenario.Validate(_command);

    [Fact] void should_not_be_successful() => _result.ShouldNotBeSuccessful();
    [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
}
