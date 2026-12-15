// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

public class and_the_events_collide : given.a_storage_with_scheduled_appends
{
    Result<AppendedWithSchedules, AppendWithSchedulesFailure> _result;

    async Task Because() =>
        _result = await _storage.AppendManyWithSchedules([EventAt(EventSequenceNumber.First), EventAt(EventSequenceNumber.First)], [Schedule("trial:vessel-1")]);

    [Fact] void should_not_be_successful() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_append_nothing() => _storage.Events.ShouldBeEmpty();
    [Fact] async Task should_schedule_nothing() => (await _schedules.Get("event-log", "trial:vessel-1")).ShouldBeNull();
}
