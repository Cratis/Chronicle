// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels.for_ReadModelsManager.given;
using Cratis.Chronicle.Schemas;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModel.when_setting_definition;

public class and_a_property_is_described_only_by_its_default : Specification
{
    const string Precise = """{"type":"object","properties":{"email":{"default":null,"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""";
    readonly TestKitSilo _silo = new();
    ReadModel _readModel;
    ReadModelDefinition _result;

    async Task Establish()
    {
        var storage = Substitute.For<IStorage<ReadModelDefinition>>();
        storage.State = Create(Precise);
        _silo.Options.StorageFactory = _ => storage;
        _readModel = await _silo.CreateGrainAsync<ReadModel>("model+store");
    }

    async Task Because()
    {
        await _readModel.SetDefinition(Create("""{"type":"object","properties":{"email":{"default":null}}}"""));
        _result = await _readModel.GetDefinition();
    }

    [Fact] void should_keep_the_type_and_protection_metadata() => _result.Schemas[ReadModelGeneration.First].ToJson().ShouldEqual(JsonSchema.FromJson(Precise).ToJson());

    static ReadModelDefinition Create(string schema) => a_read_models_manager.DefinitionFor("model", "Model") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromJson(schema) }
    };
}
