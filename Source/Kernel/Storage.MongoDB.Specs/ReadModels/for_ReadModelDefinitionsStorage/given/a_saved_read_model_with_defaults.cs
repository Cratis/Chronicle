// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;

public class a_saved_read_model_with_defaults(MongoDBFixture fixture) : a_read_model_definitions_storage(fixture)
{
    const string Schema =
        """
        {"type":"object","properties":{
            "rate":{"type":"number","default":RATE},
            "price":{"type":"number","default":19.90},
            "total":{"type":"number","default":100.00},
            "offset":{"type":"number","default":-0.0},
            "tiny":{"type":"number","default":1E-20},
            "sequence":{"type":"integer","default":9007199254740993},
            "address":{"type":"object","default":{"latitude":59.91}},
            "steps":{"type":"array","items":{"type":"number"},"default":[0.1,0.7]}}}
        """;

    protected ReadModelDefinition _stored;

    async Task Establish()
    {
        await _storage.Save(WithRate("0.1"));
        _stored = (await _storage.FindOrDefault("orders"))!;
    }

    protected static ReadModelDefinition WithRate(string rate) => Definition("orders") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema>
        {
            [ReadModelGeneration.First] = JsonSchema.FromJson(Schema.Replace("RATE", rate, StringComparison.Ordinal))
        }
    };
}
