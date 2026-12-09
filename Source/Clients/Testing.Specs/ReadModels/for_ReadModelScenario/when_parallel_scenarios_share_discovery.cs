// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario;

public class when_parallel_scenarios_share_discovery : Specification
{
    static readonly AsyncLocal<DefinitionCount?> _count = new();

    [Fact]
    async Task should_share_definition_work_and_keep_projected_state_separate()
    {
        _ = Defaults.Instance;
        var count = new DefinitionCount();
        _count.Value = count;
        try
        {
            var results = await Task.WhenAll(Task.Run(() => RunScenario("first")), Task.Run(() => RunScenario("second")));

            // One definition for store registration and one for the scenario fold before registration policies.
            count.Value.ShouldEqual(2);
            results.ShouldEqual([("first", "first"), ("second", "second")]);
        }
        finally
        {
            _count.Value = null;
        }
    }

    static async Task<(string Key, string Value)> RunScenario(string value)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var artifacts = new InMemoryClientArtifactsProvider
        {
            EventTypes = [typeof(Recorded)],
            Projections = [typeof(CountedProjection)]
        };
        var defaults = new Defaults(artifacts, services);
        using var store = (Events.EventStoreForTesting)defaults.EventStore;
        using var scenario = new ReadModelScenario<CountedModel>(null, defaults, services);
        await scenario.Given.ForEventSource(value).Events(new Recorded(value));
        var instance = scenario.Instances.Single();
        return (instance.Key.Value, instance.Value.Value);
    }

    [EventType("testing-catalog-parallel-projection-recorded")]
    record Recorded(string Value);

    record CountedModel(string Value);

    sealed class DefinitionCount
    {
        internal int Value;
    }

    sealed class CountedProjection : IProjectionFor<CountedModel>
    {
        public void Define(IProjectionBuilderFor<CountedModel> builder)
        {
            if (_count.Value is { } count) Interlocked.Increment(ref count.Value);
            builder.From<Recorded>(from => from.Set(model => model.Value).To(@event => @event.Value));
        }
    }
}
