// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class an_append_with_schedules_whose_acknowledgment_is_lost : an_event_sequence_with_schedules
{
    protected const string FirstKey = "trial:vessel-1";
    protected const string SecondKey = "trial:vessel-2";

    /// <summary>
    /// Whether storage retries the write and collides with it, instead of throwing.
    /// </summary>
    protected bool _reportNumbersAsTaken;

    /// <summary>
    /// What happens in storage between the commit and the read-back.
    /// </summary>
    protected Func<Task> _sinceTheCommit = () => Task.CompletedTask;

    void Establish()
    {
        _eventHashCalculator.Calculate(Arg.Any<EventTypeId>(), Arg.Any<EventSourceId>(), Arg.Any<ExpandoObject>()).Returns((EventHash)"submitted-hash");
        _eventSequenceStorage.ReadBackAppend(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<CancellationToken>())
            .Returns(call => _durableStorage.ReadBackAppend(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1), call.ArgAt<CancellationToken>(2)));
    }

    protected async Task<AppendManyResult> AppendAndLoseTheAcknowledgment(CorrelationId correlationId, params ScheduledAppendRequest[] schedules)
    {
        ((IAppendWithSchedulesStorage)_eventSequenceStorage).AppendManyWithSchedules(Arg.Any<IEnumerable<EventToAppendToStorage>>(), Arg.Any<IReadOnlyList<ScheduledAppend>>())
            .Returns(async call =>
            {
                var events = call.Arg<IEnumerable<EventToAppendToStorage>>().ToArray();
                (await _durableStorage.AppendManyWithSchedules(events, call.Arg<IReadOnlyList<ScheduledAppend>>())).IsSuccess.ShouldBeTrue();
                await _sinceTheCommit();
                if (!_reportNumbersAsTaken) throw new SimulatedStorageError();
                return Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Failed(new DuplicateEventSequenceNumber(events[^1].SequenceNumber.Next()));
            });

        return await Append(correlationId, schedules);
    }

    protected Task<AppendManyResult> Append(CorrelationId correlationId, params ScheduledAppendRequest[] schedules) =>
        _eventSequence.AppendManyWithSchedules([AnEvent], correlationId, [], Identity.System, new(new Dictionary<EventSourceId, ConcurrencyScope>()), schedules);

    protected async Task Claim(string key)
    {
        var pending = await _schedules.Get(SequenceId.Value, key);
        (await _schedules.TryClaim(pending!, _due, _due.AddMinutes(1))).ShouldBeTrue();
    }

    protected async Task Replace(string key)
    {
        var stored = await _schedules.Get(SequenceId.Value, key);
        (await _schedules.Schedule(stored! with { Fingerprint = "replaced" })).Outcome.ShouldEqual(ScheduleOutcome.Scheduled);
    }
}
