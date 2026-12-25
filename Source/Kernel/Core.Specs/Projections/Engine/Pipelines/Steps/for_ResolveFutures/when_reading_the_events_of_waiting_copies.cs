// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

[PerFactSpecificationLifecycle]
public class when_reading_the_events_of_waiting_copies : given.a_resolve_futures_step_over_a_real_grain
{
    readonly for_ProjectionPipelineManager.given.ManualTimeProvider _time = new();
    readonly List<AppendedEvent> _stored = [];
    readonly HashSet<ulong> _unreadable = [];
    int _reads;
    int _applied;

    void Establish()
    {
        _onChildNext = _ => _applied++;
        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>()).Returns(call =>
        {
            _reads++;
            var start = call.ArgAt<EventSequenceNumber>(0).Value;
            var end = call.ArgAt<EventSequenceNumber>(1).Value;
            if (_unreadable.Any(number => number >= start && number <= end)) throw new InvalidOperationException("The event cannot be read.");
            var cursor = Substitute.For<IEventCursor>();
            cursor.Current.Returns(_stored.Where(@event => @event.Context.SequenceNumber.Value >= start && @event.Context.SequenceNumber.Value <= end).ToArray());
            cursor.MoveNext().Returns(true, false);
            return cursor;
        });
        _tracker = new ProjectionFuturesTracker(_time) { HasPending = true };
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink, _telemetry.Metrics, FuturesTelemetry.Key);
    }

    [Fact]
    public async Task should_read_adjacent_events_for_the_same_parent_together()
    {
        await CopiesWaitAt([.. Enumerable.Range(1, 50).Select(number => (ulong)number)]);

        await HandleEvent();

        _reads.ShouldEqual(1);
        _applied.ShouldEqual(50);
    }

    [Fact]
    public async Task should_not_read_the_events_between_copies_that_are_far_apart()
    {
        await CopiesWaitAt(1, 1000);

        await HandleEvent();

        _reads.ShouldEqual(2);
        _applied.ShouldEqual(2);
    }

    [Fact]
    public async Task should_not_read_the_event_of_a_copy_with_a_known_event_sequence()
    {
        await _grain.AddFuture(FutureAt(1));

        await HandleEvent();

        _reads.ShouldEqual(0);
        _applied.ShouldEqual(1);
    }

    [Fact]
    public async Task should_read_an_event_of_another_sequence_once_for_each_sequence_the_projection_moves_to()
    {
        await CopiesWaitAt(1);
        _stored[0] = _stored[0] with { Context = _stored[0].Context with { EventSourceId = "another" } };

        await HandleEvent();
        await HandleEvent();
        _reads.ShouldEqual(1);

        _projection.EventSequenceId.Returns(new EventSequenceId("another-sequence"));
        await HandleEvent();
        _reads.ShouldEqual(2);

        _projection.EventSequenceId.Returns(EventSequenceId.Log);
        await HandleEvent();
        _reads.ShouldEqual(3);
        _applied.ShouldEqual(0);
    }

    [Fact]
    public async Task should_keep_the_copy_and_read_again_after_a_minute_when_the_read_fails()
    {
        await CopiesWaitAt(1);
        _unreadable.Add(1);

        await HandleEvent();
        await HandleEvent();
        _reads.ShouldEqual(1);
        _applied.ShouldEqual(0);

        _unreadable.Clear();
        _time.Advance(TimeSpan.FromMinutes(1));
        await HandleEvent();

        _applied.ShouldEqual(1);
        (await _grain.GetFuturesWithReferences()).ShouldBeEmpty();
    }

    [Fact]
    public async Task should_apply_the_other_copies_when_one_event_cannot_be_read()
    {
        await CopiesWaitAt(1, 2, 3);
        _unreadable.Add(1);

        await HandleEvent();

        _applied.ShouldEqual(2);
        (await _grain.GetFuturesWithReferences()).Single().Event.Context.SequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
    }

    [Fact]
    public async Task should_not_read_again_for_each_event_when_the_events_of_several_copies_are_missing()
    {
        await CopiesWaitAt(1, 2, 3);
        _stored.Clear();

        await HandleEvent();
        await HandleEvent();
        await HandleEvent();

        _reads.ShouldEqual(1);
        _applied.ShouldEqual(0);
        (await _grain.GetFuturesWithReferences()).Count().ShouldEqual(3);
    }

    async Task CopiesWaitAt(params ulong[] numbers)
    {
        foreach (var number in numbers)
        {
            var future = FutureAt(number) with { EventSequenceId = null };
            _stored.Add(future.Event);
            await _grain.AddFuture(future);
        }
    }

    async Task HandleEvent() => await _step.Perform(_projection, _context);
}
