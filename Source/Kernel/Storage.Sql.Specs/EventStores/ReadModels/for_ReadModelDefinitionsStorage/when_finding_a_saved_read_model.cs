// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sql.EventStores.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.Sql.for_Database.given;
using KernelDefinition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ReadModels.for_ReadModelDefinitionsStorage;

public class when_finding_a_saved_read_model : a_sqlite_database
{
    ReadModelDefinitionsStorage _storage;
    KernelDefinition _definition;
    KernelDefinition? _result;

    async Task Establish()
    {
        _storage = new("read-models-store", _database);
        _definition = OrdersReadModel.Definition();
        await _storage.Save(_definition);
    }

    async Task Because() => _result = await _storage.FindOrDefault(_definition.Identifier);

    [Theory]
    [InlineData(TimeOfDayFormat.Date)]
    [InlineData(TimeOfDayFormat.Text)]
    async Task should_round_trip_the_time_of_day_format(TimeOfDayFormat format)
    {
        await _storage.Save(_definition with { TimesOfDay = format });

        (await _storage.FindOrDefault(_definition.Identifier))!.TimesOfDay.ShouldEqual(format);
    }

    [Fact] void should_return_the_definition() => (_result?.Identifier).ShouldEqual(_definition.Identifier);
    [Fact] void should_return_all_generations() => _result!.Schemas.Keys.Order().ShouldEqual(_definition.Schemas.Keys.Order());
    [Fact] void should_return_every_schema() => _definition.Schemas.All(_ => JsonNode.DeepEquals(JsonNode.Parse(_result!.Schemas[_.Key].ToJson()), JsonNode.Parse(_.Value.ToJson()))).ShouldBeTrue();
}
