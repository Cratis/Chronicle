// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

public class and_both_are_valid : given.a_storage_with_schedules
{
    Result<AppendedWithSchedules, AppendWithSchedulesFailure> _result;
    ScheduledAppend? _scheduled;

    async Task Because()
    {
        _result = await _storage.AppendManyWithSchedules([EventAt(0)], [Schedule("trial:vessel-1")]);
        _scheduled = await _schedules.Get(_eventSequenceId.Value, "trial:vessel-1");
    }

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] async Task should_append_the_event() => (await _storage.GetTailSequenceNumber()).Value.ShouldEqual(0UL);
    [Fact] void should_schedule_the_append() => _scheduled?.Revision.ShouldEqual(1L);
}
