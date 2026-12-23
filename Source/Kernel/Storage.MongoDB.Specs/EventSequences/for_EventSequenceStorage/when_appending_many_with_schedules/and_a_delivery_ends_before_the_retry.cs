// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Monads;
using MongoDB.Bson;
using MongoDB.Driver;
using Tag = Cratis.Chronicle.Concepts.Events.Tag;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_delivery_ends_before_the_retry(ReplicaSetMongoDBFixture fixture) : given.a_batch_behind_an_open_transaction(fixture)
{
    Result<AppendedWithSchedules, AppendWithSchedulesFailure> _result;
    IMongoCollection<BsonDocument> _rawSchedules;
    Queue<Tag> _tags;

    async Task Establish()
    {
        _tags = new(["urgent"]);
        _rawSchedules = _collection.Database.GetCollection<BsonDocument>(WellKnownCollectionNames.ScheduledAppends);
        await _schedules.Schedule(Schedule("delivering"));
        var pending = await _schedules.Get("event-log", "delivering");
        (await _schedules.TryClaim(pending!, _due, _due.AddMinutes(1))).ShouldBeTrue();
        await _rawSchedules.InsertOneAsync(_blocker, ScheduledAppends.ScheduledAppendDocuments.From(Schedule("blocked")));
    }

    async Task Because() => _result = await _storage.AppendManyWithSchedules([EventAt(0) with { Tags = TagsReadableOnce() }], [Schedule("delivering"), Schedule("blocked")]);

    protected override void OnFirstConflict()
    {
        _rawSchedules.DeleteOne(new BsonDocument("_id", ScheduledAppends.ScheduledAppendDocuments.Id("event-log", "delivering")));
        _blocker.AbortTransaction();
    }

    [Fact] void should_have_been_aborted_once() => _conflicts.ShouldEqual(1);
    [Fact] void should_report_only_the_schedules_of_the_attempt_that_was_committed() => _result.GetResult().Schedules.Select(_ => _.Outcome).ShouldEqual([ScheduleOutcome.Scheduled, ScheduleOutcome.Scheduled]);
    [Fact] async Task should_append_the_event_once() => (await _storage.GetCount()).Value.ShouldEqual(1UL);
    [Fact] async Task should_keep_the_tags_of_the_event() => (await _rawEvents.Find(new BsonDocument()).SingleAsync())["tags"].AsBsonArray.Select(_ => _.AsString).ShouldEqual(["urgent"]);

    IEnumerable<Tag> TagsReadableOnce()
    {
        while (_tags.TryDequeue(out var tag))
        {
            yield return tag;
        }
    }
}
