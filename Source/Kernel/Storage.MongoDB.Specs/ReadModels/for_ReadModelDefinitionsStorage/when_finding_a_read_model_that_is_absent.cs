// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_finding_a_read_model_that_is_absent(MongoDBFixture fixture) : a_read_model_definitions_storage(fixture)
{
    ReadModelDefinition? _result;

    Task Establish() => _storage.Save(Definition("orders"));

    async Task Because() => _result = await _storage.FindOrDefault("missing");

    [Fact] void should_return_null() => _result.ShouldBeNull();
}
