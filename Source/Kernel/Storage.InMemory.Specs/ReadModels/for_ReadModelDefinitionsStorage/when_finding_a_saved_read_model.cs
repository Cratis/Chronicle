// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.InMemory.ReadModels.for_ReadModelDefinitionsStorage;

public class when_finding_a_saved_read_model : Specification
{
    static ReadModelDefinition Definition(string identifier) => new(
        identifier,
        "container",
        "Display",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromJson("{\"type\":\"object\"}") },
        []);

    ReadModelDefinition? _result;

    async Task Because()
    {
        var storage = new ReadModelDefinitionsStorage();
        await storage.Save(Definition("orders"));
        _result = await storage.FindOrDefault("orders");
    }

    [Fact] void should_return_the_definition() => _result!.Identifier.Value.ShouldEqual("orders");

    [Theory]
    [InlineData(TimeOfDayFormat.Date)]
    [InlineData(TimeOfDayFormat.Text)]
    async Task should_round_trip_the_time_of_day_format(TimeOfDayFormat format)
    {
        var storage = new ReadModelDefinitionsStorage();
        await storage.Save(Definition("orders") with { TimesOfDay = format });

        (await storage.Get("orders")).TimesOfDay.ShouldEqual(format);
    }
}
