// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails.given;

public class a_run_failing_at_its_third_event : for_ProjectionObserverSubscriber.given.a_subscriber_receiving_bulk_results
{
    protected static readonly Key _otherPartition = (Key)"another-partition";
    protected AppendedEvent _secondEvent;
    protected AppendedEvent _thirdEvent;

    void Establish()
    {
        _secondEvent = _event with { Context = _event.Context with { SequenceNumber = 2UL } };
        _thirdEvent = _event with { Context = _event.Context with { SequenceNumber = 3UL } };
        _cachedPipeline.Handle(Arg.Any<AppendedEvent>()).Returns(call => HandleOnCachedPipeline(call.Arg<AppendedEvent>()));
        _cachedPipeline.FlushBulk().Returns(new BulkFlushResult(null, []));
    }

    protected virtual ProjectionEventContext HandleOnCachedPipeline(AppendedEvent @event) =>
        @event == _thirdEvent ? throw new InvalidOperationException("boom") : ContextFor(@event);

    protected async Task Deliver(ObservationOrigin origin = ObservationOrigin.Live) =>
        _result = await _subscriber.OnNext(_partition, [_event, _secondEvent, _thirdEvent], new(null) { Origin = origin });
}
