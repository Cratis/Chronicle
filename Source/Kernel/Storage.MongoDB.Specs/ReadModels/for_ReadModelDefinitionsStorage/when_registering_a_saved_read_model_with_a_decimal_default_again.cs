// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_registering_a_saved_read_model_with_a_decimal_default_again(MongoDBFixture fixture) : a_read_model_definitions_storage(fixture)
{
    ReadModelDefinition _stored;

    async Task Because()
    {
        await _storage.Save(WithRate("0.1"));
        _stored = (await _storage.FindOrDefault("orders"))!;
    }

    [Fact] void should_not_report_a_change() => _stored.IsEquivalentTo(WithRate("0.1")).ShouldBeTrue();
    [Fact] void should_report_another_default_as_a_change() => _stored.IsEquivalentTo(WithRate("0.2")).ShouldBeFalse();

    static ReadModelDefinition WithRate(string rate) => Definition("orders") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema>
        {
            [ReadModelGeneration.First] = JsonSchema.FromJson($$$$"""{"type":"object","properties":{"rate":{"type":"number","default":{{{{rate}}}}}}}""")
        }
    };
}
