// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.InMemory.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_activating.and_no_watermark_is_persisted;

public class and_the_live_exclusion_read_runs_out_of_time : given.a_catching_up_sequence
{
    protected override EventSequenceNumber InitialNext => 5;

    async Task Establish()
    {
        await Seed(0, "source", email: "old");
        await Seed(3, "other", email: "other");
        await Seed(4, "source", email: "live");
        await Hold("source", "live");
        _stateStorage.State.ConstraintIndexCatchUpBelow = 3;
        await _log.SaveState(_stateStorage.State);
        await Reactivate();

        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns(_log.Events.Where(@event => @event.Context.SequenceNumber == new EventSequenceNumber(3)));
        cursor.MoveNext().Returns(_ => Task.FromResult(true), _ =>
        {
            _clock.Advance(new ConstraintIndexRepairOptions().TimerTurnBudget);
            return Task.FromResult(false);
        });
        _eventSequenceStorage.Configure().GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId?>(), Arg.Any<EventSourceType?>(), Arg.Any<EventStreamType?>(), Arg.Any<EventStreamId?>(), Arg.Any<IEnumerable<EventType>?>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<EventSequenceNumber>(0) == new EventSequenceNumber(3)
                ? cursor
                : new EventCursor(_log.Events.Where(@event => @event.Context.SequenceNumber >= call.ArgAt<EventSequenceNumber>(0)).ToList()));
    }

    async Task Because()
    {
        await Tick();
        await Tick();
    }

    [Fact] async Task should_preserve_the_unread_live_claim_during_catch_up() => (await Values("source")).ShouldContainOnly(Hash("live"));
}
