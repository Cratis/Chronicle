// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_schedule_is_being_delivered(ReplicaSetMongoDBFixture fixture) : given.a_storage_with_schedules(fixture)
{
    Result<AppendedWithSchedules, AppendWithSchedulesFailure> _result;
    ScheduledAppend? _other;

    async Task Establish()
    {
        await _schedules.Schedule(Schedule("trial:vessel-1"));
        var pending = await _schedules.Get("event-log", "trial:vessel-1");
        (await _schedules.TryClaim(pending!, _due, _due.AddMinutes(1))).ShouldBeTrue();
    }

    async Task Because()
    {
        _result = await _storage.AppendManyWithSchedules([EventAt(0)], [Schedule("other"), Schedule("trial:vessel-1", "two")]);
        _other = await _schedules.Get("event-log", "other");
    }

    [Fact] void should_not_be_successful() => _result.IsSuccess.ShouldBeFalse();
    [Fact] async Task should_append_nothing() => (await _rawEvents.CountDocumentsAsync(new global::MongoDB.Bson.BsonDocument())).ShouldEqual(0L);
    [Fact] void should_schedule_nothing_of_the_others() => _other.ShouldBeNull();
}
