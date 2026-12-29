// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_the_last_handled_position;

[Collection(MongoDBCollection.Name)]
public class and_the_position_is_not_a_number(MongoDBFixture fixture) : Cratis.Chronicle.Storage.Sinks.for_ISink.given.an_accumulating_read_model<MongoSinkHarness>
{
    MongoSinkHarness _mongo;
    LastHandledPosition _result;

    protected override MongoSinkHarness CreateHarness() => _mongo = new() { Fixture = fixture };

    async Task Establish() => await _mongo.Database.GetCollection<BsonDocument>(ContainerName).InsertOneAsync(
        new BsonDocument { { "_id", "counter-1" }, { WellKnownProperties.LastHandledEventSequenceNumber, "not-a-number" } });

    async Task Because() => _result = await _sink.GetLastHandledPosition(_key);

    [Fact] public void should_report_unknown() => _result.ShouldEqual(LastHandledPosition.Unknown);
}
