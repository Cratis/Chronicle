// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_waking;

public class an_append_is_fenced_on_its_last_attempt : given.a_scheduled_appends_grain
{
    readonly int _previousAttempts = new ScheduledAppendsOptions().MaxAttempts - 1;
    ScheduledAppend _postponed;
    ScheduledAppend _delivered;

    async Task Establish()
    {
        await Schedule(_now);
        for (var attempt = 0; attempt < _previousAttempts; attempt++)
        {
            var schedule = (await _schedules.Get(EventSequenceId, Key))!;
            await _schedules.TryClaim(schedule, _now, _now.AddMinutes(1));
            await _schedules.RecordRefusal(EventSequenceId, Key, schedule.Revision, "previous refusal", _now, _now);
        }

        _sequence.AppendWithIdempotencyKey(Arg.Any<EventToAppend>(), Arg.Any<IdempotencyKey>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScope>())
            .Returns(new IdempotentAppendResult(AppendResult.Failed(_correlationId, [AppendError.EventSourceIsBeingMerged])), Appended());
    }

    async Task Because()
    {
        await _grain.Wake();
        _postponed = (await _schedules.Get(EventSequenceId, Key))!;
        _clock.Now = _now.AddSeconds(1);
        await _grain.Wake();
        _delivered = (await _schedules.Get(EventSequenceId, Key))!;
    }

    [Fact] void should_postpone_without_spending_the_last_attempt()
    {
        _postponed.State.ShouldEqual(ScheduledAppendState.Pending);
        _postponed.Attempts.ShouldEqual(_previousAttempts);
        _postponed.NextAttempt.ShouldEqual(_now.AddSeconds(1));
    }

    [Fact] void should_deliver_when_the_retry_is_accepted() => _delivered.State.ShouldEqual(ScheduledAppendState.Delivered);
}
