// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario;

public class when_parallel_scenarios_share_discovery : Specification
{
    [Fact]
    async Task should_keep_projected_state_separate()
    {
        var results = await Task.WhenAll(Task.Run(() => RunScenario("first")), Task.Run(() => RunScenario("second")));

        results.ShouldEqual([("first", "first"), ("second", "second")]);
    }

    static async Task<(string Key, string Value)> RunScenario(string value)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var artifacts = new InMemoryClientArtifactsProvider
        {
            EventTypes = [typeof(Recorded)],
            Projections = [typeof(RecordedProjection)]
        };
        var defaults = new Defaults(artifacts, services);
        using var store = (Events.EventStoreForTesting)defaults.EventStore;
        using var scenario = new ReadModelScenario<RecordedModel>(null, defaults, services);
        await scenario.Given.ForEventSource(value).Events(new Recorded(value));
        var instance = scenario.Instances.Single();
        return (instance.Key.Value, instance.Value.Value);
    }

    [EventType("testing-catalog-parallel-projection-recorded")]
    record Recorded(string Value);

    record RecordedModel(string Value);

    sealed class RecordedProjection : IProjectionFor<RecordedModel>
    {
        public void Define(IProjectionBuilderFor<RecordedModel> builder) =>
            builder.From<Recorded>(from => from.Set(model => model.Value).To(@event => @event.Value));
    }
}
