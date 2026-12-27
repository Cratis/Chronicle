// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_another_sink_ends_a_replay;

[Collection(MongoDBCollection.Name)]
public class and_the_container_becomes_dates(and_the_container_becomes_dates.context context) : MongoDBGiven<and_the_container_becomes_dates.context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : given.an_overlapping_write(fixture)
    {
        protected override TimeOfDayFormat Before => TimeOfDayFormat.Text;

        protected override TimeOfDayFormat After => TimeOfDayFormat.Date;
    }

    [Fact] void should_leave_every_time_as_a_date() => Context.Documents.Select(_ => _["At"].BsonType).Distinct().ShouldContainOnly(BsonType.DateTime);
    [Fact] void should_report_the_refused_write() => (Context.Error is not null || Context.Failures.Any()).ShouldBeTrue();
}
