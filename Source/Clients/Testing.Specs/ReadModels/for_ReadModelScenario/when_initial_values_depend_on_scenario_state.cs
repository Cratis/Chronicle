// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Testing.Events;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario;

public class when_initial_values_depend_on_scenario_state : Specification
{
    static readonly AsyncLocal<string?> _initialValue = new();

    [Fact]
    async Task should_use_each_scenarios_initial_values()
    {
        var artifacts = new InMemoryClientArtifactsProvider
        {
            EventTypes = [typeof(Recorded)],
            Projections = [typeof(ProjectionWithInitialValues)]
        };

        var results = await Task.WhenAll(
            Task.Run(() => RunScenario(artifacts, "first")),
            Task.Run(() => RunScenario(artifacts, "second")))
            .WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        results.ShouldEqual(["first", "second"]);
    }

    static string RunScenario(IClientArtifactsProvider artifacts, string initialValue)
    {
        _initialValue.Value = initialValue;
        var defaults = new Defaults(artifacts);
        using var store = (EventStoreForTesting)defaults.EventStore;
        using var scenario = new ReadModelScenario<Model>(null, defaults);
        var initialState = JsonNode.Parse(scenario.ProjectionDefinition()!.InitialModelState, new JsonNodeOptions { PropertyNameCaseInsensitive = true });
        return initialState![nameof(Model.InitialValue)]!.GetValue<string>();
    }

    [EventType("testing-catalog-scenario-initial-values-recorded")]
    record Recorded(string Value);

    record Model(string InitialValue, string Value);

    sealed class ProjectionWithInitialValues : IProjectionFor<Model>
    {
        public void Define(IProjectionBuilderFor<Model> builder)
        {
            builder.WithInitialValues(() => new(_initialValue.Value ?? "unconfigured", string.Empty));
            builder.From<Recorded>(from => from.Set(model => model.Value).To(@event => @event.Value));
        }
    }
}
