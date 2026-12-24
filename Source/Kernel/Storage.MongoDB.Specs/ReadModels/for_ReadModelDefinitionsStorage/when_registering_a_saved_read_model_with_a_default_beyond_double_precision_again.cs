// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_registering_a_saved_read_model_with_a_default_beyond_double_precision_again(MongoDBFixture fixture) : a_read_model_definitions_storage(fixture)
{
    const string LongDecimal = "123.456789012345678901";
    const string TooLong = "0.12345678901234567890123456789012345";
    ReadModelDefinition _withLostDigits;
    ReadModelDefinition _savedAgain;
    Exception _tooLongError;

    async Task Because()
    {
        await _storage.Save(WithRate(LongDecimal));

        // Earlier versions stored the number as a double.
        await _database.GetCollection<BsonDocument>(WellKnownCollectionNames.ReadModelDefinitions).UpdateOneAsync(
            new BsonDocument(),
            new BsonDocument("$set", new BsonDocument("schemas.1.properties.rate.default", 123.45678901234568d)));
        _withLostDigits = (await _storage.FindOrDefault("orders"))!;

        await _storage.Save(WithRate(LongDecimal));
        _savedAgain = (await _storage.FindOrDefault("orders"))!;
        _tooLongError = await Catch.Exception(async () =>
        {
            await _storage.Save(WithRate(TooLong));
            await _storage.Save(WithRate(TooLong));
        });
    }

    [Fact] void should_read_a_default_that_lost_digits_as_it_is_stored() => _withLostDigits.IsEquivalentTo(WithRate("123.45678901234568")).ShouldBeTrue();
    [Fact] void should_not_report_a_change_once_it_is_saved_again() => _savedAgain.IsEquivalentTo(WithRate(LongDecimal)).ShouldBeTrue();
    [Fact] void should_keep_accepting_a_number_with_too_many_digits() => _tooLongError.ShouldBeNull();

    static ReadModelDefinition WithRate(string rate) => Definition("orders") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema>
        {
            [ReadModelGeneration.First] = JsonSchema.FromJson($$$$"""{"type":"object","properties":{"rate":{"type":"number","default":{{{{rate}}}}}}}""")
        }
    };
}
