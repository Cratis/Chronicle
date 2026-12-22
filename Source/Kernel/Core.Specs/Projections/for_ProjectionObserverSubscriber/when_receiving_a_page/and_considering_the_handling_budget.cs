// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber;

[PerFactSpecificationLifecycle]
public class and_considering_the_handling_budget : given.a_page_subscriber
{
    readonly Clock _clock = new();

    protected override TimeProvider CreateTimeProvider() => _clock;

    void Establish()
    {
        // Make the first two events one run. The budget can expire inside it or before the next run.
        _events[0] = _events[0] with { Context = _events[0].Context with { EventSourceId = _events[1].Context.EventSourceId } };
        _cachedPipeline.When(pipeline => pipeline.Handle(Arg.Any<AppendedEvent>())).Do(_ => _clock.Advance(TimeSpan.FromMilliseconds(600)));
    }

    [Theory]
    [InlineData(500, 1, 1)]
    [InlineData(500, 3, 1)]
    [InlineData(900, 3, 2)]
    [InlineData(null, 3, 3)]
    public async Task should_acknowledge_only_the_events_handled_with_at_least_one_event(int? budgetMilliseconds, int pageSize, int expectedCount)
    {
        var budget = budgetMilliseconds is { } milliseconds ? TimeSpan.FromMilliseconds(milliseconds) : (TimeSpan?)null;

        var result = await _subscriber.OnNextPage(_events.Take(pageSize), new(null) { HandlingBudget = budget });

        _handled.ShouldEqual(_events.Take(expectedCount).Select(@event => @event.Context.SequenceNumber));
        result.State.ShouldEqual(ObserverSubscriberState.Ok);
        result.LastSuccessfulObservation.ShouldEqual(_events[expectedCount - 1].Context.SequenceNumber);
    }

    sealed class Clock : TimeProvider
    {
        long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan duration) => _ticks += duration.Ticks;
    }
}
