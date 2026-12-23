// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB;
using MongoDB.Bson;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering_a_read_model_again;

public class and_its_stored_default_lost_digits : given.a_read_models_manager
{
    /// <summary>
    /// Gets the definitions as earlier versions stored them, with the declared number as a double in MongoDB.
    /// </summary>
    protected override IEnumerable<ReadModelDefinition> PersistedDefinitions =>
        [WithSchema(JsonSchema.FromJson(BsonDocument.Parse(Declared().ToJson()).ToSchemaJson()))];

    Task Because() => _manager.Register([WithSchema(Declared())]);

    [Fact] void should_not_request_a_replay() => _sinkChangeReplays.DidNotReceiveWithAnyArgs().Request(default!, default!);
    [Fact] void should_not_start_a_replay() => _sinkChangeReplays.DidNotReceiveWithAnyArgs().Start(default!);
    [Fact] async Task should_keep_the_declared_number() => (await _manager.GetDefinitions()).Single().Schemas[ReadModelGeneration.First].ToJson().ShouldEqual(Declared().ToJson());

    static JsonSchema Declared() => JsonSchema.FromJson("""{"type":"object","properties":{"rate":{"type":"number","default":123.456789012345678901}}}""");

    static ReadModelDefinition WithSchema(JsonSchema schema) => DefinitionFor("orders", "Orders") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema }
    };
}
