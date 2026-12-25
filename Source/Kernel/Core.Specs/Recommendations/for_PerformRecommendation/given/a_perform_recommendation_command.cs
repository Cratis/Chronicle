// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Recommendations.for_PerformRecommendation.given;

public class a_perform_recommendation_command : Specification
{
    protected readonly RecommendationId _recommendationId = RecommendationId.New();
    protected readonly CommandScenario<PerformRecommendation> _scenario = ChronicleCommandScenario.For<PerformRecommendation>();
    protected IRecommendationsManager _manager;
    protected CommandResult _result;

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        _manager = Substitute.For<IRecommendationsManager>();
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IRecommendationsManager>(0, new RecommendationsManagerKey("some-event-store", "some-namespace")).Returns(_manager);
        _scenario.Services.AddSingleton(storage);
        _scenario.Services.AddSingleton(grainFactory);
    }

    async Task Destroy() => await _scenario.DisposeAsync();

    protected Task<CommandResult> Perform() => _scenario.Execute(new PerformRecommendation("some-event-store", "some-namespace", _recommendationId));
}
