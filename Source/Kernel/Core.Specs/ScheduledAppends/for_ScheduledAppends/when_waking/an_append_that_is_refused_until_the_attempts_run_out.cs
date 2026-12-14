// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_waking;

public class an_append_that_is_refused_until_the_attempts_run_out : given.a_scheduled_appends_grain
{
    ScheduledAppend _schedule;

    async Task Establish()
    {
        await Schedule(_now);
        _sequence
            .AppendWithIdempotencyKey(Arg.Any<EventToAppend>(), Arg.Any<Concepts.EventSequences.IdempotencyKey>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Concepts.Auditing.Causation>>(), Arg.Any<Concepts.Identities.Identity>(), Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScope>())
            .Returns<IdempotentAppendResult>(_ => throw new InvalidOperationException("The stream is closed."));
    }

    async Task Because()
    {
        for (var attempt = 0; attempt < new Configuration.ScheduledAppendsOptions().MaxAttempts; attempt++)
        {
            _clock.Now = _clock.Now.AddHours(1);
            await _grain.Wake();
        }

        _schedule = (await _schedules.Get(EventSequenceId, Key))!;
    }

    [Fact] void should_mark_it_failed() => _schedule.State.ShouldEqual(ScheduledAppendState.Failed);
    [Fact] void should_keep_the_last_error() => _schedule.LastError.ShouldEqual("The stream is closed.");
    [Fact] void should_have_tried_every_attempt() => _schedule.Attempts.ShouldEqual(new Configuration.ScheduledAppendsOptions().MaxAttempts);
}
