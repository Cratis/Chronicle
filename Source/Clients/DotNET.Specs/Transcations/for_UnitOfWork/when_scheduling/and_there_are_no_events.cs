// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Transactions.for_UnitOfWork.when_scheduling;

public class and_there_are_no_events : given.a_unit_of_work
{
    Exception _caught;

    async Task Because()
    {
        _unitOfWork.AddScheduledEvents(EventSequenceId.Log, [new ScheduledEvent("trial", DateTimeOffset.UtcNow.AddDays(1), new EventForEventSourceId(EventSourceId.New(), new Expired()))]);
        _caught = await Record.ExceptionAsync(() => _unitOfWork.Commit());
    }

    [Fact] void should_refuse_because_there_is_nothing_to_commit_them_with() => _caught.ShouldBeOfExactType<UnitOfWorkSchedulesNotSupported>();

    [EventType]
    record Expired;
}
