// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels.for_ReadModelsManager.given;
using Cratis.Chronicle.Schemas;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModel.when_setting_definition;

public class and_the_stored_definition_is_more_precise : Specification
{
    const string Precise = """{"type":"object","properties":{"email":{"default":null,"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""";
    const string Submitted = """{"type":"object","properties":{"email":{"default":null}}}""";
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
        await _readModel.SetDefinition(Create(Submitted));
        _result = await _readModel.GetDefinition();
    }

    [Fact] void should_store_exactly_what_the_manager_decided() => _result.Schemas[ReadModelGeneration.First].ToJson().ShouldEqual(JsonSchema.FromJson(Submitted).ToJson());

    static ReadModelDefinition Create(string schema) => a_read_models_manager.DefinitionFor("model", "Model") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromJson(schema) }
    };
}
