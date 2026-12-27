// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_storing_the_time_of_day_format(MongoDBFixture fixture) : a_read_model_definitions_storage(fixture)
{
    [Theory]
    [InlineData(TimeOfDayFormat.Date)]
    [InlineData(TimeOfDayFormat.Text)]
    async Task should_round_trip_the_format(TimeOfDayFormat format)
    {
        await _storage.Save(Definition("orders") with { TimesOfDay = format });

        (await _storage.Get("orders")).TimesOfDay.ShouldEqual(format);
    }

    [Fact]
    async Task should_read_pre_format_documents_as_dates()
    {
        await _database.GetCollection<BsonDocument>(WellKnownCollectionNames.ReadModelDefinitions).InsertOneAsync(BsonDocument.Parse(StoredDocument.Orders));

        (await _storage.Get("orders")).TimesOfDay.ShouldEqual(TimeOfDayFormat.Date);
    }
}
