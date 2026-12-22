// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_default_only_property_accompanies_a_changed_schema : given.a_read_models_manager
{
    static readonly ReadModelIdentifier _identifier = "protected-model";
    JsonSchema _stored;

    async Task Establish() => await _manager.Register([Create("""{"type":"object","properties":{"email":{"default":null,"type":"string","compliance":[{"metadataType":"PII","details":""}]},"age":{"type":"integer","format":"int32?"},"removed":{"type":"string"}}}""")]);

    async Task Because()
    {
        await _manager.Register([Create("""{"type":"object","properties":{"email":{"default":null},"age":{"type":"integer","format":"int32"},"added":{"type":"string"}}}""")]);
        _stored = (await _manager.GetDefinitions()).Single().Schemas[ReadModelGeneration.First];
    }

    [Fact] void should_keep_the_protection_and_apply_every_other_change() => _stored.ToJson().ShouldEqual(
        JsonSchema.FromJson("""{"type":"object","properties":{"email":{"default":null,"type":"string","compliance":[{"metadataType":"PII","details":""}]},"age":{"type":"integer","format":"int32"},"added":{"type":"string"}}}""").ToJson());

    static ReadModelDefinition Create(string schema) => DefinitionFor(_identifier, "Protected") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = JsonSchema.FromJson(schema) }
    };
}
