// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using MongoDB.Bson;

namespace Cratis.Chronicle.MongoDB.Integration.Sinks.for_Sink.when_another_sink_ends_a_replay;

[Collection(MongoDBCollection.Name)]
public class and_the_container_becomes_text(and_the_container_becomes_text.context context) : MongoDBGiven<and_the_container_becomes_text.context>(context)
{
    public class context(ChronicleInProcessFixture fixture) : given.an_overlapping_write(fixture)
    {
        protected override TimeOfDayFormat Before => TimeOfDayFormat.Date;

        protected override TimeOfDayFormat After => TimeOfDayFormat.Text;
    }

    [Fact] void should_leave_every_time_as_text() => Context.Documents.Select(_ => _["At"].BsonType).Distinct().ShouldContainOnly(BsonType.String);
    [Fact] void should_report_the_refused_write() => (Context.Error is not null || Context.Failures.Any()).ShouldBeTrue();
}
