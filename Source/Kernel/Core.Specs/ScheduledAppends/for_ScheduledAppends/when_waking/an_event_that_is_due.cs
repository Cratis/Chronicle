// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_waking;

public class an_event_that_is_due : given.a_scheduled_appends_grain
{
    EventToAppend _appended;
    IdempotencyKey _idempotencyKey;
    IEnumerable<Concepts.Auditing.Causation> _causation;

    async Task Establish()
    {
        await Schedule(_now.AddDays(14));
        _clock.Now = _now.AddDays(14);
        _sequence
            .AppendWithIdempotencyKey(Arg.Do<EventToAppend>(_ => _appended = _), Arg.Do<IdempotencyKey>(_ => _idempotencyKey = _), Arg.Any<CorrelationId>(), Arg.Do<IEnumerable<Concepts.Auditing.Causation>>(_ => _causation = _), _causedBy, Arg.Any<Concepts.EventSequences.Concurrency.ConcurrencyScope>())
            .Returns(_ => Appended(42));
    }

    async Task Because() => await _grain.Wake();

    [Fact] void should_append_the_event() => _appended.EventSourceId.Value.ShouldEqual("vessel-1");
    [Fact] void should_append_with_the_key_and_revision_as_the_idempotency_key() => _idempotencyKey.Value.ShouldEqual($"scheduled-append:{Key}:1");
    [Fact] void should_say_the_event_occurred_when_it_was_due() => _appended.Occurred.ShouldEqual(_now.AddDays(14));
    [Fact] void should_add_the_schedule_to_the_causation() => _causation.Last().Type.ShouldEqual(ScheduledAppends.CausationType);
    [Fact] async Task should_record_it_as_delivered() => (await _schedules.Get(EventSequenceId, Key))!.State.ShouldEqual(ScheduledAppendState.Delivered);
    [Fact] async Task should_record_the_sequence_number() => (await _schedules.Get(EventSequenceId, Key))!.SequenceNumber.ShouldEqual(42UL);
}
