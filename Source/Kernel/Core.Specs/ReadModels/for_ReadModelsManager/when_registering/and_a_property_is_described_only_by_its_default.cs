// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_property_is_described_only_by_its_default : given.a_read_models_manager
{
    const string Precise = """{"type":"object","properties":{"email":{"default":null,"type":"string","compliance":[{"metadataType":"PII","details":""}],"security":[{"metadataType":"Encrypted","details":""}]}}}""";
    const string DefaultOnly = """{"type":"object","properties":{"email":{"default":null}}}""";
    static readonly ReadModelIdentifier _identifier = "protected-model";
    ReadModelDefinition _stored;
    bool _unchanged;

    async Task Establish()
    {
        await _manager.Register([Create(Precise)]);
        _readModelGrain.ClearReceivedCalls();
    }

    async Task Because()
    {
        _unchanged = await _manager.IsUnchanged([Create(DefaultOnly)]);
        await _manager.Register([Create(DefaultOnly)]);
        _stored = (await _manager.GetDefinitions()).Single();
    }

    [Fact] void should_consider_the_definition_unchanged() => _unchanged.ShouldBeTrue();
    [Fact] void should_keep_the_type_and_protection_metadata() => _stored.Schemas[ReadModelGeneration.First].ToJson().ShouldEqual(JsonSchema.FromJson(Precise).ToJson());
    [Fact] void should_not_set_the_definition_on_the_read_model() => _readModelGrain.DidNotReceiveWithAnyArgs().SetDefinition(default!);

    static ReadModelDefinition Create(string schema) => DefinitionFor(_identifier, "Protected") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromJson(schema) }
    };
}
