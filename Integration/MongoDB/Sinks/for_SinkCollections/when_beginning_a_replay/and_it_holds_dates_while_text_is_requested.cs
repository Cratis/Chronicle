// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_SinkCollections.when_beginning_a_replay;

[Collection(MongoDBCollection.Name)]
public class and_it_holds_dates_while_text_is_requested(and_it_holds_dates_while_text_is_requested.context context)
    : MongoDBGiven<and_it_holds_dates_while_text_is_requested.context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : given.a_leftover_shadow(fixture)
    {
        protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

        protected override Task CreateLeftoverShadow() => _database.CreateCollectionAsync(ShadowName);
    }

    [Fact] void should_replay_into_a_container_that_holds_text() => Context.ShadowRefusesOthers.ShouldBeTrue();
    [Fact] void should_write_the_time_as_text() => Context.Documents.Single()["At"].BsonType.ShouldEqual(BsonType.String);
}
