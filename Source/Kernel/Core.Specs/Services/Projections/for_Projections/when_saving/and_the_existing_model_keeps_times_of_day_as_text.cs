// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine.DeclarationLanguage;
using Cratis.Chronicle.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Services.Projections.for_Projections.when_saving;

public class and_the_existing_model_keeps_times_of_day_as_text : given.all_dependencies
{
    IReadModelsManager _manager;

    void Establish()
    {
        _manager = Substitute.For<IReadModelsManager>();
        _manager.GetDefinitions().Returns([_readModelDefinition with
        {
            TimesOfDay = TimeOfDayFormat.Text,
            Sink = _readModelDefinition.Sink with { Type = new SinkTypeId(WellKnownSinkTypes.MongoDB.Value.ToUpperInvariant()) }
        }]);
        _grainFactory.GetGrain<IReadModelsManager>(Arg.Any<string>()).Returns(_manager);
        var projections = Substitute.For<IProjectionsManager>();
        projections.GetProjectionDefinitions().Returns([]);
        _grainFactory.GetGrain<IProjectionsManager>(Arg.Any<string>()).Returns(projections);
    }

    [Theory]
    [InlineData(false, TimeOfDayFormat.Text)]
    [InlineData(true, TimeOfDayFormat.Date)]
    async Task should_keep_the_format_only_when_the_sink_type_stays_the_same(bool graph, TimeOfDayFormat expected)
    {
        _languageService.IsGraphDeclaration(Arg.Any<string>()).Returns(graph);
        _languageService.CompileGraph(Arg.Any<string>(), Arg.Any<ProjectionOwner>(), Arg.Any<IEnumerable<EventTypeSchema>>(), Arg.Any<EventGenerationDelivery>())
            .Returns(Result.Success<CompiledGraph, CompilerErrors>(new(_projectionDefinition, _readModelDefinition with
            {
                Sink = _readModelDefinition.Sink with { Type = WellKnownSinkTypes.Neo4j }
            })));

        var result = await _service.Save(new()
        {
            EventStore = EventStore,
            Namespace = EventStoreNamespace,
            EventSequenceId = "event-log",
            Declaration = "projection",
            DraftReadModel = new()
            {
                Identifier = _readModelDefinition.Identifier,
                ContainerName = _readModelDefinition.ContainerName,
                DisplayName = "Model",
                Schema = _readModelDefinition.GetSchemaForLatestGeneration().ToJson()
            }
        });

        result.Errors.ShouldBeEmpty();
        await _manager.Received(1).UpdateDefinition(Arg.Is<ReadModelDefinition>(_ => _.TimesOfDay == expected));
    }
}
