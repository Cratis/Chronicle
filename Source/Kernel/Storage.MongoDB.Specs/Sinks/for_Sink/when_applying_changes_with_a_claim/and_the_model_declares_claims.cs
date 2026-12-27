// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_applying_changes_with_a_claim;

[Collection(MongoDBCollection.Name)]
public class and_the_model_declares_claims(MongoDBFixture fixture) : given.a_mongo_claim(fixture)
{
    SinkClaimOutcome _outcome;

    protected override ReadModelDefinition CreateReadModelDefinition() => base.CreateReadModelDefinition() with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema>
        {
            [ReadModelGeneration.First] = JsonSchema.FromJson("""{"type":"object","properties":{"__claims":{"type":"string"}}}""")
        }
    };

    async Task Because()
    {
        var claim = Claim();
        var changes = Changes(new PropertiesChanged<ExpandoObject>(new ExpandoObject(), [new PropertyDifference("__claims", null, "business value")]));
        _outcome = (await _sink.ApplyChangesWithClaim(_key, changes, 10, SinkWriteMode.Always, claim)).Outcome;
    }

    [Fact] void should_not_store_bookkeeping() => _outcome.ShouldEqual(SinkClaimOutcome.NotStored);

    [Fact]
    async Task should_write_and_read_the_user_property()
    {
        var state = (IDictionary<string, object?>)(await _sink.FindOrDefault(_key))!;
        state["__claims"].ShouldEqual("business value");
    }
}
