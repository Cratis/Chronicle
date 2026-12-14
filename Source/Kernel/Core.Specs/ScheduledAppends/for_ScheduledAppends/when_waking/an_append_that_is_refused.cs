// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_waking;

public class an_append_that_is_refused : given.a_scheduled_appends_grain
{
    ScheduledAppend _schedule;

    async Task Establish()
    {
        await Schedule(_now);
        _sequence
            .AppendWithIdempotencyKey(Arg.Any<EventToAppend>(), Arg.Any<Concepts.EventSequences.IdempotencyKey>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Concepts.Auditing.Causation>>(), Arg.Any<Concepts.Identities.Identity>(), Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScope>())
            .Returns(_ => new IdempotentAppendResult(AppendResult.Failed(_correlationId, [AppendError.ConstraintIndexUnavailable])));
    }

    async Task Because()
    {
        await _grain.Wake();
        _schedule = (await _schedules.Get(EventSequenceId, Key))!;
    }

    [Fact] void should_try_again_later() => _schedule.State.ShouldEqual(ScheduledAppendState.Pending);
    [Fact] void should_count_the_attempt() => _schedule.Attempts.ShouldEqual(1);
    [Fact] void should_try_again_after_the_backoff() => _schedule.NextAttempt.ShouldEqual(_now.AddSeconds(1));
    [Fact] void should_keep_the_reason() => _schedule.LastError.ShouldNotBeNull();
}
