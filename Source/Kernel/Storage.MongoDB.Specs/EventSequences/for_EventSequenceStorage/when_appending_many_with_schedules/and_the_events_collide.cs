// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_events_collide(ReplicaSetMongoDBFixture fixture) : given.a_storage_with_schedules(fixture)
{
    Result<AppendedWithSchedules, AppendWithSchedulesFailure> _result;

    async Task Establish() => await _storage.AppendMany([EventAt(0)]);

    async Task Because() => _result = await _storage.AppendManyWithSchedules([EventAt(0)], [Schedule("trial:vessel-1")]);

    [Fact] void should_not_be_successful() => _result.IsSuccess.ShouldBeFalse();
    [Fact] async Task should_schedule_nothing() => (await _schedules.Get("event-log", "trial:vessel-1")).ShouldBeNull();
}
