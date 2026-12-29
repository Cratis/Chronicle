// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_SinkCollections.when_beginning_a_replay;

[Collection(MongoDBCollection.Name)]
public class and_it_holds_text_while_dates_are_requested(and_it_holds_text_while_dates_are_requested.context context)
    : MongoDBGiven<and_it_holds_text_while_dates_are_requested.context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : given.a_leftover_shadow(fixture)
    {
        protected override TimeOfDayFormat Requested => TimeOfDayFormat.Date;

        protected override async Task CreateLeftoverShadow()
        {
            await _database.CreateCollectionAsync(ShadowName, new CreateCollectionOptions<BsonDocument> { Validator = for_TextTimeContainers.given.a_text_container.Validator });
            await Container(ShadowName).Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
                new BsonDocument { { "_id", 1 }, { "__cratis_times_of_day", 1 } },
                new CreateIndexOptions { Name = "cratis_times_of_day_as_text" }));
        }
    }

    [Fact] void should_replay_into_a_container_that_holds_dates() => Context.ShadowRefusesOthers.ShouldBeFalse();
    [Fact] void should_write_the_time_as_a_date() => Context.Documents.Single()["At"].BsonType.ShouldEqual(BsonType.DateTime);
}
