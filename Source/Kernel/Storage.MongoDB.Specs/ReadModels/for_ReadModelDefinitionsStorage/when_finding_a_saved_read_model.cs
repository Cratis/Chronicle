// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_finding_a_saved_read_model(MongoDBFixture fixture) : a_read_model_definitions_storage(fixture)
{
    ReadModelDefinition _definition;
    ReadModelDefinition? _result;

    Task Establish()
    {
        _definition = Definition("orders");
        return _storage.Save(_definition);
    }

    async Task Because() => _result = await _storage.FindOrDefault(_definition.Identifier);

    [Fact] void should_return_the_definition() => (_result?.Identifier).ShouldEqual(_definition.Identifier);
    [Fact] void should_return_all_generations() => _result!.Schemas.Keys.Order().ShouldEqual(_definition.Schemas.Keys.Order());
    [Fact] void should_return_every_schema() => _definition.Schemas.All(_ => JsonNode.DeepEquals(JsonNode.Parse(_result!.Schemas[_.Key].ToJson()), JsonNode.Parse(_.Value.ToJson()))).ShouldBeTrue();
}
