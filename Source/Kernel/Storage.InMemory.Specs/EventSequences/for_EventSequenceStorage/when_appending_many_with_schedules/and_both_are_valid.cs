// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

public class and_both_are_valid : given.a_storage_with_scheduled_appends
{
    Result<AppendedWithSchedules, AppendWithSchedulesFailure> _result;
    ScheduledAppend? _scheduled;

    async Task Because()
    {
        _result = await _storage.AppendManyWithSchedules([EventAt(EventSequenceNumber.First)], [Schedule("trial:vessel-1")]);
        _scheduled = await _schedules.Get("event-log", "trial:vessel-1");
    }

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_append_the_event() => _storage.Events.Count().ShouldEqual(1);
    [Fact] void should_schedule_the_append() => _scheduled?.Revision.ShouldEqual(1L);
    [Fact] void should_report_the_schedule_as_scheduled() => _result.TryGetResult(out var committed).ShouldBeTrue();
}
